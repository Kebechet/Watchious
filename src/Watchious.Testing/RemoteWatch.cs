using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Watchious.Hosting;
using Watchious.Preview;

namespace Watchious.Testing;

/// <summary>How a test starts an app on a watch.</summary>
public sealed class RemoteWatchOptions : WatchScreenOptions
{
    /// <summary>How long the app may take from its start until it shows its first page.</summary>
    public TimeSpan StartTimeout { get; set; } = TimeSpan.FromSeconds(60);
}

/// <summary>
/// An app that runs on a watch, an emulator or a simulator, with the real watch APIs. A test looks at it and uses it as a
/// TestWatch.
/// </summary>
/// <remarks>
/// <code>
/// await using var watch = await RemoteWatch.StartAsync(new WearOSApp("com.companyname.myapp"));
/// await watch.Find&lt;Button&gt;("+1").TapAsync();
/// watch.Find&lt;Label&gt;("Count: 1");
/// </code>
/// Only a Debug build of the app takes part, which has to be installed. What it stored earlier is still there. Its events go to
/// the app itself and not through the watch's touch screen, and a control counts as shown however the watch draws it. As the
/// app is started anew for each RemoteWatch, two on the same watch can't be used at the same time.
/// </remarks>
public sealed class RemoteWatch : WatchScreen
{
    private readonly RemoteApp _remoteApp;
    private readonly RemoteWatchOptions _options;
    private readonly InspectorRelay _relay = new();
    private readonly CancellationTokenSource _stopping = new();
    private readonly Dictionary<string, TaskCompletionSource<EventAnswer>> _answers = [];
    private readonly Dictionary<string, TaskCompletionSource> _unfinished = [];
    private readonly List<string> _log = [];
    private readonly string _token = Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
    private readonly WebApplication _inspector;
    private Task _listening = Task.CompletedTask;
    private bool _isConnected;
    private bool _hasCalled;
    private int _requestCount;

    private RemoteWatch(RemoteApp app, RemoteWatchOptions options)
        : base(options)
    {
        _remoteApp = app;
        _options = options;
        var url = app.IsOnNetwork ? "http://0.0.0.0:0" : "http://127.0.0.1:0";
        _inspector = WatchiousInspector.Start(new WatchiousInspectorOptions { Url = url, AccessToken = _token, OpenBrowser = false }, _relay);
    }

    /// <summary>The app's log, the oldest line first: "Information MyApp.HomePage: The page was opened."</summary>
    public IReadOnlyList<string> Log => Read<IReadOnlyList<string>>(() => [.. _log]);

    /// <summary>Starts the app, anew when it runs already.</summary>
    /// <param name="app">The app and its watch.</param>
    /// <param name="options">How to start it.</param>
    /// <param name="cancellationToken">Stops the start.</param>
    /// <returns>The watch, once the app's first page is there, or the one of the options' Route.</returns>
    public static async Task<RemoteWatch> StartAsync(RemoteApp app, RemoteWatchOptions? options = null, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(app);
        options ??= new RemoteWatchOptions();
        var watch = new RemoteWatch(app, options);
        try
        {
            await watch.ConnectAsync(cancellationToken);
            await watch.ShowFirstPageAsync(options.StartTimeout);
        }
        catch (TimeoutException exception) when (watch.HasStoppedCalling)
        {
            await watch.DisposeAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw new TimeoutException(
                $"{app} was started and called, but then stopped calling, before its first page was there. Its log on the watch may say why.", exception);
        }
        catch
        {
            // What failed first says more than what fails after it.
            await watch.DisposeAsync().AsTask().ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            throw;
        }

        return watch;
    }

    /// <summary>
    /// Saves what the watch shows as a PNG file that Google Play and the App Store take: as large as the screen, without a
    /// frame and without an alpha channel.
    /// </summary>
    /// <remarks>
    /// It waits until the screen rests, as after an animation. A screen that never does, such as one with a timer, is taken as
    /// it is after 15 seconds.
    /// </remarks>
    /// <param name="path">The file.</param>
    /// <param name="cancellationToken">Stops it.</param>
    /// <returns>A task that ends once the file is there.</returns>
    public async Task TakeScreenshotAsync(string path, CancellationToken cancellationToken = default)
    {
        await SaveScreenshotAsync(path, cancellationToken);
    }

    /// <summary>Ends the app too.</summary>
    public override async ValueTask DisposeAsync()
    {
        try
        {
            await _remoteApp.StopAsync();
        }
        finally
        {
            await _stopping.CancelAsync();
            await _listening;
            // Ends the request that the app left open for its next event. Disposing alone would make the server log an error.
            await _inspector.StopAsync();
            await _inspector.DisposeAsync();
            _stopping.Dispose();
        }
    }

    internal async Task<Screenshot> SaveScreenshotAsync(string path, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(path);
        var screenshot = await Screenshot.TakeAtRestAsync(
            async () =>
            {
                Read(ThrowIfFailed);
                var png = await _remoteApp.TakeScreenshotAsync(cancellationToken);
                return Screenshot.Read(png);
            },
            TimeProvider.System,
            cancellationToken);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        await File.WriteAllBytesAsync(path, screenshot.ToPng(), cancellationToken);
        return screenshot;
    }

    private protected override Task<EventAnswer> DispatchAsync(ulong eventHandlerId, string eventName, string? value)
    {
        return AskAsync(new InspectorRequest(Id: eventHandlerId, Name: eventName, Value: value));
    }

    private protected override async Task<bool> TryOpenRouteAsync(string route)
    {
        var answer = await AskAsync(new InspectorRequest(Route: route));
        return answer.Problem is null;
    }

    private async Task ConnectAsync(CancellationToken cancellationToken)
    {
        await _inspector.StartAsync(cancellationToken);
        _listening = ListenAsync();
        var port = new Uri(_inspector.Urls.First()).Port;
        var computer = _remoteApp.IsOnNetwork ? FindAddressInNetwork() : "localhost";
        await _remoteApp.StartAsync(new Uri($"http://{computer}:{port}/{_token}/inspector/app"), cancellationToken);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        while (!Read(() => _isConnected))
        {
            if (watch.Elapsed > _options.StartTimeout)
            {
                throw new TimeoutException(string.Create(
                    CultureInfo.InvariantCulture,
                    $"{_remoteApp} was started, but didn't call back within {_options.StartTimeout.TotalSeconds:0.#} s. Only a Debug build does so."));
            }

            await Task.Delay(50, cancellationToken);
        }
    }

    private bool HasStoppedCalling => Read(() => _hasCalled && !_isConnected);

    // The app answers once it has handled the request and the watch shows the result.
    private async Task<EventAnswer> AskAsync(InspectorRequest request)
    {
        var id = Interlocked.Increment(ref _requestCount).ToString(CultureInfo.InvariantCulture);
        var answer = new TaskCompletionSource<EventAnswer>(TaskCreationOptions.RunContinuationsAsynchronously);
        Read(() =>
        {
            ThrowIfFailed();
            if (!_isConnected)
            {
                throw Ended();
            }

            _answers.Add(id, answer);
        });
        _relay.EnqueueFromPage(JsonSerializer.SerializeToUtf8Bytes(request with { Request = id }, InspectorJsonContext.Default.InspectorRequest));
        try
        {
            return await answer.Task.WaitAsync(_options.Timeout);
        }
        catch (TimeoutException)
        {
            Read(ThrowIfFailed);
            throw new TimeoutException(string.Create(
                CultureInfo.InvariantCulture,
                $"{_remoteApp} didn't answer within {_options.Timeout.TotalSeconds:0.#} s. It may have ended, its page {Route} may be busy, or the watch has put it to sleep."));
        }
        finally
        {
            Read(() => _answers.Remove(id));
        }
    }

    private async Task ListenAsync()
    {
        try
        {
            await foreach (var (bytes, type) in _relay.ListenAsync(_stopping.Token))
            {
                if (type == WebSocketMessageType.Binary)
                {
                    ApplyPatches(bytes);
                }
                else
                {
                    Receive(JsonDocument.Parse(bytes).RootElement);
                }
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception exception)
        {
            // Another version of Watchious than the test's, perhaps.
            AddError(new InvalidOperationException($"{_remoteApp} sent something that the test can't read: {exception.Message}", exception));
            Disconnect();
        }
    }

    private void Receive(JsonElement message)
    {
        if (message.TryGetProperty("answer", out var answer))
        {
            var id = answer.GetProperty("request").GetString()!;
            var rest = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            if (answer.GetProperty("isAtWork").GetBoolean())
            {
                Read(() => _unfinished.Add(id, rest));
            }
            else
            {
                rest.SetResult();
            }

            Read(() => _answers.GetValueOrDefault(id))?.TrySetResult(new EventAnswer(answer.GetProperty("problem").GetString(), rest.Task));
        }
        else if (message.TryGetProperty("finished", out var finished))
        {
            var id = finished.GetString()!;
            Read(() =>
            {
                _unfinished.GetValueOrDefault(id)?.SetResult();
                _unfinished.Remove(id);
            });
        }
        else if (message.TryGetProperty("uncaught", out var exception))
        {
            AddError(new RemoteAppException(exception.GetString()!));
        }
        else if (message.TryGetProperty("log", out var line))
        {
            var text = $"{line.GetProperty("level").GetString()} {line.GetProperty("category").GetString()}: {line.GetProperty("message").GetString()}";
            Read(() => _log.Add(text));
        }
        else if (message.TryGetProperty("status", out var status))
        {
            if (status.GetString() == "reset")
            {
                Clear();
                Read(() => _isConnected = _hasCalled = true);
            }
            else if (status.GetString() == "waiting")
            {
                Disconnect();
            }
        }
    }

    // The app has ended, or its activity was replaced, in which case it calls again.
    private void Disconnect()
    {
        var waiting = Read(() =>
        {
            _isConnected = false;
            foreach (var rest in _unfinished.Values)
            {
                rest.SetResult();
            }

            _unfinished.Clear();
            return _answers.Values.ToArray();
        });
        foreach (var answer in waiting)
        {
            answer.TrySetException(Ended());
        }
    }

    private InvalidOperationException Ended()
    {
        return new InvalidOperationException($"{_remoteApp} has ended. If nothing in the test or the app's Log tells why, another test may have started it anew.");
    }

    // Of the network that leads out of this computer. Nothing is sent: 192.0.2.1 is an address for documentation.
    private static string FindAddressInNetwork()
    {
        using var socket = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
        socket.Connect("192.0.2.1", 9);
        return ((IPEndPoint)socket.LocalEndPoint!).Address.ToString();
    }
}
