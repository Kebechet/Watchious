using System.Buffers;
using System.Buffers.Binary;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Hosting;

// Mirrors a running app to the Watchious inspector (dotnet run -f net10.0 -- --inspector on the developer's
// machine): every patch batch the native host gets, the events the watch dispatches, the app's log and the errors, and
// it dispatches the events the inspector page sends. The native host keeps working if the inspector is unreachable.
// Kebechet.Watchious.Testing's RemoteWatch is such an inspector too, which a test uses the app through.
//
// Plain HTTP requests, because a real Apple Watch gives apps no sockets, and WebSockets only while they stream audio
// (https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos); URLSession's HTTP is what
// it allows. POST <url>/start opens a session, POST <url>/messages?session=... sends what is queued, as frames of a
// kind byte (1 a patch batch, 2 JSON), a little-endian length and the payload, GET <url>/events?session=... waits for
// the page's clicks, and POST <url>/stop?session=... ends the session.
internal sealed class InspectorHost : IWatchiousHost, IAsyncDisposable
{
    public const byte BatchFrame = 1;
    public const byte JsonFrame = 2;

    // Batches wait here until the connection is up; past this many unsent messages the inspector is given up, since
    // a mirror with a batch missing would show a wrong tree.
    private const int MaxPendingMessages = 10_000;

    private const int MaxRequestBytes = 256 * 1024;

    private static readonly TimeSpan ConnectTimeout = TimeSpan.FromSeconds(10);

    // Longer than the inspector holds a GET for the page's events open (20 s).
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(40);

    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(2);

    private readonly IWatchiousHost _host;
    private readonly WatchiousApp _app;
    private readonly ILogger _logger;
    private readonly HttpClient _http = CreateHttpClient();
    private readonly CancellationTokenSource _stopping = new();
    private readonly Channel<OutgoingMessage> _outgoing = Channel.CreateBounded<OutgoingMessage>(
        new BoundedChannelOptions(MaxPendingMessages) { SingleReader = true });

    private readonly Task _connection;
    private volatile bool _isStopped;
    private volatile Task _lastApplied = Task.CompletedTask;
    private IReadOnlyList<IInspectedGlance> _glance = [];

    public InspectorHost(
        IWatchiousHost host,
        Uri inspectorUrl,
        WatchiousApp app,
        ILogger logger)
    {
        _host = host;
        _app = app;
        _logger = logger;
        _connection = RunAsync(inspectorUrl, _stopping.Token);
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        var applied = _host.ApplyPatches(patches);
        _lastApplied = applied;
        if (!_isStopped)
        {
            Enqueue(new OutgoingMessage(BatchFrame, patches.ToArray()));
        }

        return applied;
    }

    public void ReportError(Exception exception)
    {
        _host.ReportError(exception);
        WriteJson(new Dictionary<string, string> { ["error"] = exception.ToString() });
    }

    // Also what a page shows itself, or what only a developer hears of.
    public void ReportUncaught(Exception exception)
    {
        WriteJson(new Dictionary<string, string> { ["uncaught"] = exception.ToString() });
    }

    public void ReportEvent(ulong eventHandlerId, string eventName, string? value)
    {
        WriteJson(new InspectorEvent(eventHandlerId, eventName, value));
    }

    public void ReportLog(LogLevel level, string category, string text)
    {
        WriteJson(new InspectorLog(new InspectorLogLine(level.ToString(), category, text)));
    }

    // Once they have started. What they show from then on follows by itself.
    public void Mirror(IEnumerable<IInspectedGlance> glance)
    {
        _glance = [.. glance];
        foreach (var contents in _glance)
        {
            contents.Listener = ReportGlance;
        }

        ReportAllGlance();
    }

    private void ReportAllGlance()
    {
        foreach (var shown in _glance.SelectMany(contents => contents.Read()))
        {
            ReportGlance(shown);
        }
    }

    private void ReportGlance(InspectedGlance shown)
    {
        var line = new InspectorGlanceLine(shown.Id, OperatingSystem.IsAndroid() ? "wearos" : "watchos", shown.Types, shown.Data);
        WriteJson(shown.Types is null ? new InspectorGlance(Card: line) : new InspectorGlance(Complication: line));
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var contents in _glance)
        {
            contents.Listener = null;
        }

        StopMirroring();
        await _stopping.CancelAsync();
        try
        {
            await _connection;
        }
        catch (OperationCanceledException)
        {
        }

        _http.Dispose();
        _stopping.Dispose();
    }

    // Android's own HTTP stack refuses plain http:// (cleartext traffic) unless the app allows it, so there .NET's
    // sockets handler talks to the inspector, which adb reverse makes localhost. Elsewhere the platform's handler: on
    // watchOS URLSession, the only way out of a real watch.
    private static HttpClient CreateHttpClient()
    {
        HttpMessageHandler handler = OperatingSystem.IsAndroid() ? new SocketsHttpHandler() : new HttpClientHandler();
        return new HttpClient(handler) { Timeout = RequestTimeout };
    }

    private void WriteJson<T>(T message)
    {
        if (_isStopped)
        {
            return;
        }

        var json = JsonSerializer.SerializeToUtf8Bytes(message, InspectorJsonContext.Default.GetTypeInfo(typeof(T))!);
        Enqueue(new OutgoingMessage(JsonFrame, json));
    }

    private void Enqueue(OutgoingMessage message)
    {
        if (!_outgoing.Writer.TryWrite(message))
        {
            StopMirroring();
        }
    }

    // Nothing more is queued: the inspector is unreachable, went away or fell too far behind.
    private void StopMirroring()
    {
        _isStopped = true;
        _outgoing.Writer.TryComplete();
    }

    private async Task RunAsync(Uri inspectorUrl, CancellationToken cancellationToken)
    {
        string session;
        try
        {
            using var connectTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            connectTimeout.CancelAfter(ConnectTimeout);
            using var response = await _http.PostAsync(Endpoint(inspectorUrl, "start"), content: null, connectTimeout.Token);
            response.EnsureSuccessStatusCode();
            session = await response.Content.ReadAsStringAsync(connectTimeout.Token);
        }
        catch (Exception exception)
        {
            // No inspector listening, or an address that isn't http:// or https://: the app runs on without it.
            StopMirroring();
            _logger.LogWarning("The inspector at {InspectorUrl} can't be reached ({Reason}); the app runs without it.",
                inspectorUrl, exception.Message);
            return;
        }

        var query = "?session=" + Uri.EscapeDataString(session);
        var receiving = ReceiveEventsAsync(Endpoint(inspectorUrl, "events" + query), cancellationToken);
        try
        {
            await SendAsync(Endpoint(inspectorUrl, "messages" + query), cancellationToken);
        }
        finally
        {
            StopMirroring();
            // Given up or disposed: the page must not go on clicking in an app it no longer mirrors.
            await TellStoppedAsync(Endpoint(inspectorUrl, "stop" + query));
        }

        await receiving;
    }

    private async Task SendAsync(Uri messagesUrl, CancellationToken cancellationToken)
    {
        var request = new ArrayBufferWriter<byte>();
        try
        {
            while (await _outgoing.Reader.WaitToReadAsync(cancellationToken))
            {
                request.ResetWrittenCount();
                while (request.WrittenCount < MaxRequestBytes && _outgoing.Reader.TryRead(out var message))
                {
                    WriteFrame(request, message);
                }

                using var content = new ByteArrayContent(request.WrittenSpan.ToArray());
                using var response = await _http.PostAsync(messagesUrl, content, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    // Another app started since, or the inspector forgot this one.
                    return;
                }
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
        }
    }

    private static void WriteFrame(ArrayBufferWriter<byte> request, OutgoingMessage message)
    {
        var header = request.GetSpan(5);
        header[0] = message.Kind;
        BinaryPrimitives.WriteInt32LittleEndian(header[1..], message.Payload.Length);
        request.Advance(5);
        request.Write(message.Payload);
    }

    private async Task ReceiveEventsAsync(Uri eventsUrl, CancellationToken cancellationToken)
    {
        try
        {
            while (!_isStopped)
            {
                using var response = await _http.GetAsync(eventsUrl, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    return;
                }

                var json = await response.Content.ReadAsByteArrayAsync(cancellationToken);
                foreach (var request in ReadRequests(json))
                {
                    // Not awaited, as on the watch hosts: a handler that waits for a later click must not hold that click
                    // up.
                    _ = request.Request is null ? RunFromPageAsync(request) : AnswerAsync(request, request.Request);
                }
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
        }
        finally
        {
            StopMirroring();
        }
    }

    private async Task TellStoppedAsync(Uri stopUrl)
    {
        try
        {
            using var timeout = new CancellationTokenSource(StopTimeout);
            using var response = await _http.PostAsync(stopUrl, content: null, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // The inspector notices on its own when the app stops asking for events.
        }
    }

    // The inspector sends only JSON objects; a batch that still can't be read is skipped, so that it doesn't end the
    // inspector's clicks.
    private static InspectorRequest[] ReadRequests(byte[] json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, InspectorJsonContext.Default.InspectorRequestArray) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    // An exception in the app's handler reaches the watch through the renderer. What fails here is the dispatch
    // itself, such as a click on a handler that a newer batch replaced before the page showed it: that is the
    // inspector's problem, so only the inspector hears of it and the watch keeps its screen.
    private async Task RunFromPageAsync(InspectorRequest request)
    {
        try
        {
            if (request.Glance == "read")
            {
                ReportAllGlance();
            }
            else if (request.Glance == "update")
            {
                await Task.WhenAll(_glance.Select(contents => contents.UpdateAllAsync(_stopping.Token)));
            }
            else if (request.Route is not null)
            {
                await _app.OpenRouteAsync(request.Route);
            }
            else
            {
                await _app.DispatchEventAsync(request.Id, request.Name ?? "", request.Value);
            }
        }
        catch (Exception exception)
        {
            WriteJson(new Dictionary<string, string> { ["error"] = exception.ToString() });
        }
    }

    // A test goes on once the app has done what it was asked to, or waits for something itself, and the watch shows that.
    private async Task AnswerAsync(InspectorRequest request, string id)
    {
        string? problem = null;
        var rest = Task.CompletedTask;
        try
        {
            if (request.Route is null)
            {
                rest = await _app.SettleAsync(_app.DispatchEventAsync(request.Id, request.Name ?? "", request.Value));
            }
            else if (_app.HasPage(request.Route))
            {
                await _app.SettleAsync(_app.OpenRouteAsync(request.Route));
            }
            else
            {
                problem = $"The app has no page for {request.Route}.";
            }
        }
        catch (Exception exception)
        {
            problem = exception.Message;
        }

        // The renderer takes care of a batch that failed.
        await _lastApplied.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        var isAtWork = !rest.IsCompleted;
        WriteJson(new InspectorAnswer(new InspectorAnswerLine(id, problem, isAtWork)));
        if (isAtWork)
        {
            await rest;
            await _lastApplied.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            WriteJson(new Dictionary<string, string> { ["finished"] = id });
        }
    }

    private static Uri Endpoint(Uri inspectorUrl, string relative)
    {
        return new Uri(inspectorUrl.AbsoluteUri.TrimEnd('/') + "/" + relative);
    }

    private readonly record struct OutgoingMessage(byte Kind, byte[] Payload);
}

// To the inspector: {"id": 1, "name": "click", "value": null}.
internal sealed record InspectorEvent(ulong Id, string Name, string? Value);

// To the app: an event as above, or {"route": "/session"}. With a "request": "7", it gets an InspectorAnswer. Or {"glance": "read"}, which
// is answered with an InspectorGlance for each complication and card that the watch has something of, or {"glance": "update"}, which asks
// the app for all of them again.
internal sealed record InspectorRequest(
    ulong Id = 0, string? Name = null, string? Value = null, string? Route = null, string? Request = null, string? Glance = null);

// To the inspector: {"complication": {"id": "taps", "platform": "wearos", "types": ["ShortText"], "data": "{...}"}} or {"card": {...}}, as
// from the preview's app.
internal sealed record InspectorGlance(InspectorGlanceLine? Complication = null, InspectorGlanceLine? Card = null);

internal sealed record InspectorGlanceLine(string Id, string Platform, IReadOnlyList<string>? Types, string Data);

// To the inspector: {"answer": {"request": "7", "problem": null, "isAtWork": true}}. When the app is still at work, {"finished": "7"}
// follows.
internal sealed record InspectorAnswer(InspectorAnswerLine Answer);

internal sealed record InspectorAnswerLine(string Request, string? Problem, bool IsAtWork);

// To the inspector only: {"log": {"level": "Information", "category": "MyApp.HomePage", "message": "..."}}.
internal sealed record InspectorLog(InspectorLogLine Log);

internal sealed record InspectorLogLine(string Level, string Category, string Message);
