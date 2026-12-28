using System.Buffers;
using System.Buffers.Binary;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Globalization;
using System.Runtime.Versioning;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Preview;

/// <summary>How live mode runs.</summary>
public sealed class WatchiousLiveOptions
{
    // The WatchiousLive target's default WatchiousLivePort too (Watchious.Sdk.Live.targets).
    internal const int DefaultPort = 5293;

    /// <summary>The address for the live host. http://localhost:5293 by default.</summary>
    /// <remarks>
    /// http://0.0.0.0:5293 is for an Apple Watch only, as it reaches the computer over the network. A simulator on a remote Mac
    /// comes through the WatchiousLive target's ssh tunnel and a Wear OS device through adb reverse, both to localhost.
    /// </remarks>
    public string Url { get; set; } = $"http://localhost:{DefaultPort}";

    /// <summary>
    /// As WatchiousInspectorOptions.AccessToken. Another one than this user's own goes to the WatchiousLive target as
    /// WatchiousLiveToken too.
    /// </summary>
    public string? AccessToken { get; set; }

    /// <summary>
    /// Whether the computer's browser shows the page when the app signs in with one (IWebAuthenticator). True by default. Else the log
    /// has its address.
    /// </summary>
    public bool OpenBrowser { get; set; } = true;

    /// <summary>Where the app's images are, as WatchiousPreviewOptions.ImagesDirectory.</summary>
    public string ImagesDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Resources", "Images");

    /// <summary>Where the app's fonts are, as WatchiousPreviewOptions.FontsDirectory.</summary>
    public string FontsDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Resources", "Fonts");

    /// <summary>
    /// Where the simulated watch's routes and phone answers are, as WatchiousPreviewOptions.SimulationDirectory.
    /// </summary>
    public string SimulationDirectory { get; set; } = Path.Combine(AppContext.BaseDirectory, "Simulation");

    /// <summary>Ends the app's IRuntimeSession early, as WatchiousPreviewOptions.RuntimeSessionDuration.</summary>
    public TimeSpan? RuntimeSessionDuration { get; set; }
}

/// <summary>
/// Live mode: the app's C# runs here, under the debugger, and a live host (a watch host app without .NET, on a watch, an
/// emulator or a simulator) draws it with the real SwiftUI or Compose controls.
/// </summary>
/// <remarks>
/// The live host talks plain HTTP, like the inspector's app side, as that is what every watch allows.
/// </remarks>
// The live host's paths after http://<this>/<token>:
//   POST /live/start?platform=wearos|watchos&width=&height=&density=&isRound=
//                                              starts a new instance of the app for the watch's screen (its size in
//                                              pixels); the response is its session id. The body is what the watch says of
//                                              itself: {"device": <PreviewDevice>, "settings": <as those below>,
//                                              "features": <as LiveWatch has them>}
//   GET  /live/messages?session=...&ack=N     waits up to 20 s for what the app sends. Each message is a kind byte (1 a
//                                             patch batch, 2 JSON: {"error": ...}, or a call to one of the watch's APIs, as
//                                             LiveWatch has them), its sequence number and its
//                                             length (little-endian int64 and int32) and its bytes. N is the last
//                                             sequence number the live host got: the messages after it are sent again,
//                                             as an answer can be lost on the way, and the live host skips any it has.
//   POST /live/events?session=...             one message of the host: an event, {"applied": true}, {"failed": "..."},
//                                             {"route": "/detail/7"}, the page it was opened with,
//                                             {"settings": {"battery": "83"}}, what changed of the watch, by the names
//                                             of PreviewSettings, or {"watch": {...}}, an answer or a reading of the
//                                             watch's APIs, as LiveWatch has them
//   POST /live/stop?session=...               ends the session
//   GET  /images and /images/<name>           the names of the app's images, and one of them, for the Wear OS live host,
//                                             whose APK has none of them
//   GET  /fonts and /fonts/<name>             the same for the files of its fonts
// A browser gets the page of LivePages at http://<this>/<token>/.
// A session whose live host asks for nothing for a minute ends too: the live host is gone.
public static class WatchiousLive
{
    /// <summary>Runs live mode.</summary>
    /// <param name="createApp">Creates the app, for each live host anew.</param>
    /// <param name="options">How it runs.</param>
    /// <param name="cancellationToken">Ends it, as Ctrl+C does.</param>
    /// <returns>A task that ends with it.</returns>
    public static async Task RunAsync(Func<WatchiousApp> createApp, WatchiousLiveOptions options, CancellationToken cancellationToken = default)
    {
        options.AccessToken ??= DevelopmentToken.ReadOrCreate();
        await using var server = Start(createApp, options);
        await server.StartAsync(cancellationToken);
        var hostUrl = options.Url.Replace("0.0.0.0", "<this computer>", StringComparison.Ordinal);
        Console.WriteLine($"Watchious live: {options.Url}");

        Console.WriteLine($"The watch's battery, position, permissions and notifications: {hostUrl.Replace("<this computer>", "localhost", StringComparison.Ordinal)}/{options.AccessToken}/");

        // The live hosts ship with Kebechet.Watchious.Sdk, whose WatchiousLive target starts them (Watchious.Sdk.Live.targets).
        var startLiveHost = StartLiveHostCommand(server.Urls.FirstOrDefault() ?? options.Url);
        var net = NetFramework(AppContext.TargetFrameworkName);
        Console.WriteLine($"Start the live host in the app's folder: {startLiveHost} -f {net}-android (Wear OS) or -f {net}-watchos (watchOS).");
        if (hostUrl != options.Url)
        {
            Console.WriteLine($"An Apple Watch reaches this app over the network: {startLiveHost} -f {net}-watchos -r ios-arm64 -p:WatchiousDevice=<watch> -p:WatchiousLiveUrl={hostUrl}");
        }

        // The target takes this user's token on this computer by itself.
        Console.WriteLine($"From another computer, or as another user, add -p:WatchiousLiveToken={options.AccessToken}");
        await server.WaitForShutdownAsync(cancellationToken);
    }

    // -tl:off: dotnet build's terminal logger hides what the target prints, the remote Mac's tunnel note among it. Not
    // given the app's port, the target uses the default one, and the live host would look for the app there.
    internal static string StartLiveHostCommand(string listeningUrl)
    {
        const string command = "dotnet build -t:WatchiousLive -tl:off";
        var port = Uri.TryCreate(listeningUrl, UriKind.Absolute, out var uri) ? uri.Port : WatchiousLiveOptions.DefaultPort;
        return port == WatchiousLiveOptions.DefaultPort ? command : $"{command} -p:WatchiousLivePort={port}";
    }

    // The app's watch frameworks share its .NET version, which the framework it runs on names
    // (".NETCoreApp,Version=v10.0" gives net10.0). Not Environment.Version: the runtime can be a newer one the app
    // rolled forward to.
    internal static string NetFramework(string? targetFrameworkName)
    {
        if (targetFrameworkName is null)
        {
            return $"net{Environment.Version.Major}.0";
        }

        var version = new FrameworkName(targetFrameworkName).Version;
        return $"net{version.Major}.{version.Minor}";
    }

    internal static WebApplication Start(Func<WatchiousApp> createApp, WatchiousLiveOptions options)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls(options.Url);
        builder.Logging.SetMinimumLevel(LogLevel.Warning);
        // Created by the container, so that it disposes it, and with it every running app, when the server stops.
        builder.Services.AddSingleton(_ => new LiveSessions(createApp, options.RuntimeSessionDuration));
        var web = builder.Build();
        web.UseLocalOnlyRequests();
        web.UseDevelopmentToken(options.AccessToken ?? DevelopmentToken.ReadOrCreate());
        web.UseWebSockets();

        web.MapGet("/", () => Results.Content(PageResources.ReadWithSimulation("live.html", options.SimulationDirectory), "text/html"));
        web.MapPageResources("live.js", "icons.js", "glance.js", "simulation.js", "preview.css", PageResources.IconFont);
        web.MapRunningCode();
        web.MapGet("/images", () => PreviewImages.List(options.ImagesDirectory));
        web.MapGet("/fonts", () => PreviewFonts.List(options.FontsDirectory));
        web.MapGet("/fonts/{name}", (string name) => PreviewFonts.Find(options.FontsDirectory, name));
        web.MapGet("/images/{name}", (string name, HttpResponse response) => PreviewImages.FindPicture(options.ImagesDirectory, name, response));
        web.Map("/live/page", async (HttpContext context, LiveSessions sessions, IHostApplicationLifetime lifetime) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            await sessions.Pages.RunAsync(socket, sessions, stopping.Token);
        });
        web.MapPost("/live/start", async (HttpContext context, LiveSessions sessions) =>
        {
            var start = context.Request.HasJsonContentType() ? await context.Request.ReadFromJsonAsync<LiveStart>(context.RequestAborted) : null;
            var watch = PreviewWatch.Parse(
                context.Request.Query, sessions.NotificationSchedule, options.SimulationDirectory, ComputerBrowser.Create(options.OpenBrowser), new LiveWatch(start?.Features), start?.Device);
            return Results.Text(sessions.Start(watch, start?.Settings ?? []));
        });
        web.MapGet("/live/messages", async (HttpContext context, LiveSessions sessions, IHostApplicationLifetime lifetime) =>
        {
            var session = sessions.Find(context.Request.Query["session"]);
            if (session is null)
            {
                return Results.NotFound();
            }

            var ackText = context.Request.Query["ack"].ToString();
            var received = long.TryParse(ackText, NumberStyles.None, CultureInfo.InvariantCulture, out var ack) ? ack : 0;
            // Stopping the server ends the long requests; on its own it would wait for each of them.
            using var stopping = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
            var messages = await session.TakeMessagesAsync(received, TimeSpan.FromSeconds(20), stopping.Token);
            return Results.Bytes(messages, "application/octet-stream");
        });
        web.MapPost("/live/events", async (HttpContext context, LiveSessions sessions) =>
        {
            var session = sessions.Find(context.Request.Query["session"]);
            if (session is null)
            {
                return Results.NotFound();
            }

            using var body = new MemoryStream();
            await context.Request.Body.CopyToAsync(body, context.RequestAborted);
            sessions.Receive(session, body.GetBuffer().AsSpan(0, (int)body.Length));
            return Results.NoContent();
        });
        web.MapPost("/live/stop", async (HttpContext context, LiveSessions sessions) =>
        {
            await sessions.StopAsync(context.Request.Query["session"]);
            return Results.NoContent();
        });
        return web;
    }
}

internal sealed record LiveStart(PreviewDevice? Device, Dictionary<string, string>? Settings, string[]? Features);

internal sealed class LiveSessions : IAsyncDisposable
{
    private readonly Func<WatchiousApp> _createApp;
    private readonly TimeSpan? _runtimeSessionDuration;
    private readonly ConcurrentDictionary<string, LiveSession> _sessions = new();
    private readonly CancellationTokenSource _disposed = new();
    private readonly Task _sweeping;

    public LiveSessions(Func<WatchiousApp> createApp, TimeSpan? runtimeSessionDuration)
    {
        _createApp = createApp;
        _runtimeSessionDuration = runtimeSessionDuration;
        _sweeping = SweepAsync(_disposed.Token);
    }

    public LivePages Pages { get; } = new();

    public NotificationSchedule NotificationSchedule { get; } = PreviewWatch.NewSchedule();

    // With what the live host says of its watch.
    public string Start(PreviewWatch watch, Dictionary<string, string> told)
    {
        var id = Guid.NewGuid().ToString("N");
        _sessions[id] = new LiveSession(watch, Pages, told, () => AppRun.Start(_createApp, watch, _runtimeSessionDuration, isForPage: false));
        ShowWatches();
        return id;
    }

    // From a live host.
    public void Receive(LiveSession session, ReadOnlySpan<byte> json)
    {
        var hasTold = session.Receive(json);
        if (hasTold)
        {
            ShowWatches();
        }
    }

    // What the pages change, for every watch.
    public void ReceiveFromPage(ClientMessage message)
    {
        foreach (var session in _sessions.Values)
        {
            session.ReceiveFromPage(message);
        }

        if (message.Settings?.ContainsKey("simulated") is true)
        {
            ShowWatches();
        }
    }

    // For a page that opens later than the live hosts.
    public void ShowOnPages()
    {
        ShowWatches();
        foreach (var session in _sessions.Values)
        {
            session.ShowOnPages();
        }
    }

    public LiveSession? Find(string? id)
    {
        return id is not null && _sessions.TryGetValue(id, out var session) ? session : null;
    }

    public async Task StopAsync(string? id)
    {
        if (id is not null && _sessions.TryRemove(id, out var session))
        {
            await session.DisposeAsync();
            ShowWatches();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _disposed.CancelAsync();
        await _sweeping;
        foreach (var id in _sessions.Keys)
        {
            await StopAsync(id);
        }

        _disposed.Dispose();
    }

    // With several watches, the newest one's: a live host that was stopped by force counts until the sweep.
    private void ShowWatches()
    {
        var sessions = _sessions.Values.OrderByDescending(session => session.StartedAt).ToList();
        var told = sessions.SelectMany(session => session.ReadTold()).DistinctBy(value => value.Key).ToDictionary();
        Pages.SendWatches(sessions.Count, told);
    }

    private async Task SweepAsync(CancellationToken cancellationToken)
    {
        using var timer = new PeriodicTimer(LiveSession.SweepInterval);
        try
        {
            while (await timer.WaitForNextTickAsync(cancellationToken))
            {
                foreach (var (id, session) in _sessions)
                {
                    if (session.IsGoneAfterSweep())
                    {
                        await StopAsync(id);
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}

internal sealed class LiveSession : IAsyncDisposable
{
    public static readonly TimeSpan SweepInterval = TimeSpan.FromSeconds(10);

    private const byte PatchBatch = 1;
    private const byte Json = 2;
    private const int HeaderBytes = 1 + sizeof(long) + sizeof(int);
    // A long answer would keep the live host from showing the first batches; the rest come with the next request.
    private const int MaxAnswerBytes = 1024 * 1024;
    // A minute of sweeps. Counted in sweeps rather than read from the clock, so that a server paused at a breakpoint,
    // or on a computer that slept, keeps the session of the live host that waited for it.
    private const int MaxSilentSweeps = 6;

    private readonly PreviewWatch _watch;
    private readonly LivePages _pages;
    private readonly AppRun _run;
    // What the live host says of its watch, by the names of PreviewSettings.
    private readonly ConcurrentDictionary<string, string> _told;
    private readonly Lock _lock = new();
    // What the live host hasn't confirmed it got, oldest first, numbered from 1.
    private readonly Queue<(long Sequence, SessionMessage Message)> _unconfirmed = new();
    // One request at a time reads the app's messages. Not disposed: a request may still release it, and without a
    // wait handle it holds nothing to free.
    private readonly SemaphoreSlim _reading = new(1, 1);
    private long _lastSequence;
    private CancellationTokenSource? _waiting;
    private int _silentSweeps;

    public LiveSession(PreviewWatch watch, LivePages pages, Dictionary<string, string> told, Func<AppRun> start)
    {
        _watch = watch;
        _pages = pages;
        _told = new ConcurrentDictionary<string, string>(told);
        watch.Settings = ReadSettings();
        // First, as an app may show a notification at once.
        watch.PageMessage += pages.Send;
        _run = start();
    }

    public bool IsGoneAfterSweep()
    {
        return Interlocked.Increment(ref _silentSweeps) > MaxSilentSweeps;
    }

    public long StartedAt { get; } = Stopwatch.GetTimestamp();

    // Whether the watch told something of itself.
    public bool Receive(ReadOnlySpan<byte> json)
    {
        Touch();
        var message = ClientMessage.Parse(json);
        if (message?.Settings is null)
        {
            Handle(message);
            return false;
        }

        foreach (var (name, value) in message.Value.Settings)
        {
            _told[name] = value;
        }

        FollowSettings();
        return true;
    }

    public void ReceiveFromPage(ClientMessage message)
    {
        if (message.Settings is null)
        {
            Handle(message);
        }
        else
        {
            FollowSettings();
        }
    }

    // Empty while the page's own values hold.
    public IReadOnlyCollection<KeyValuePair<string, string>> ReadTold()
    {
        return _pages.Settings.IsSimulated ? [] : _told.ToArray();
    }

    public void ShowOnPages()
    {
        _run.Notifications.ShowAgain();
        _run.WatchFace.ShowAgain();
        _run.Shortcuts.ShowAgain();
    }

    // The messages after the received sequence number: first those the live host may have lost, then what the app sent
    // since, or nothing when it sends nothing within the wait. A newer request ends an older one that still waits, as
    // the live host gave up on that one.
    public async Task<byte[]> TakeMessagesAsync(long received, TimeSpan wait, CancellationToken cancellationToken)
    {
        Touch();
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        waiting.CancelAfter(wait);
        lock (_lock)
        {
            _waiting?.Cancel();
            _waiting = waiting;
            while (_unconfirmed.TryPeek(out var oldest) && oldest.Sequence <= received)
            {
                _unconfirmed.Dequeue();
            }
        }

        try
        {
            await _reading.WaitAsync(waiting.Token);
            try
            {
                if (!HasUnconfirmed())
                {
                    var hasMessages = await _run.Outgoing.WaitToReadAsync(waiting.Token);
                    if (!hasMessages)
                    {
                        return [];
                    }
                }

                return Answer();
            }
            finally
            {
                _reading.Release();
            }
        }
        catch (OperationCanceledException)
        {
            // The wait is over, a newer request took over, or the server stops; what the app sent waits for the next
            // request.
            return [];
        }
        finally
        {
            lock (_lock)
            {
                if (_waiting == waiting)
                {
                    _waiting = null;
                }
            }

            Touch();
        }
    }

    public ValueTask DisposeAsync()
    {
        _watch.PageMessage -= _pages.Send;
        return _run.DisposeAsync();
    }

    private void Handle(ClientMessage? message)
    {
        if (message is not null)
        {
            _run.Receive(message.Value);
        }
    }

    // The app's handlers run here, so without a lock. The page and the live host can both change something at once, and the last
    // one to finish checks that it set what holds.
    private void FollowSettings()
    {
        PreviewSettings settings;
        do
        {
            settings = ReadSettings();
            _run.ChangeSettings(settings);
        }
        while (settings != ReadSettings());
    }

    // The page's, but for what the watch tells by itself. That a simulator has no battery, say, leaves the page's.
    private PreviewSettings ReadSettings()
    {
        return _pages.Settings.With(ReadTold().ToDictionary());
    }

    private bool HasUnconfirmed()
    {
        lock (_lock)
        {
            return _unconfirmed.Count > 0;
        }
    }

    // The unconfirmed messages again, then the new ones, numbered on.
    private byte[] Answer()
    {
        var answer = new ArrayBufferWriter<byte>();
        lock (_lock)
        {
            foreach (var (sequence, message) in _unconfirmed)
            {
                if (answer.WrittenCount >= MaxAnswerBytes)
                {
                    break;
                }

                Write(answer, sequence, message);
            }

            while (answer.WrittenCount < MaxAnswerBytes && _run.Outgoing.TryRead(out var message))
            {
                var sequence = ++_lastSequence;
                _unconfirmed.Enqueue((sequence, message));
                Write(answer, sequence, message);
            }
        }

        return answer.WrittenSpan.ToArray();
    }

    private static void Write(ArrayBufferWriter<byte> answer, long sequence, SessionMessage message)
    {
        var header = answer.GetSpan(HeaderBytes);
        header[0] = message.IsText ? Json : PatchBatch;
        BinaryPrimitives.WriteInt64LittleEndian(header[1..], sequence);
        BinaryPrimitives.WriteInt32LittleEndian(header[(1 + sizeof(long))..], message.Bytes.Length);
        answer.Advance(HeaderBytes);
        answer.Write(message.Bytes);
    }

    private void Touch()
    {
        Interlocked.Exchange(ref _silentSweeps, 0);
    }
}
