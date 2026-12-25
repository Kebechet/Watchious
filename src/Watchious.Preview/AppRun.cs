using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Preview;

// What a run of the app sends its client: a batch of patches (protocol v3, exactly as the watch hosts get them), or JSON
// text such as {"error": "..."}.
internal readonly record struct SessionMessage(byte[] Bytes, bool IsText);

internal enum ClientMessageKind
{
    Event,
    BatchApplied,
    BatchFailed,
    Route,
    Screen,
    Ambient,
    Accessibility,
    Permissions,
}

// What a client sends: an event, {"id": 1, "name": "click", "value": null}; {"applied": true} once it shows a batch;
// {"failed": "..."} when it couldn't apply one, with the reason (Value here); {"route": "/detail/7"} for a page to open,
// as a tapped notification does (Value too); {"screen": {"width": 384, "height": 384, "density": 2, "isRound": true}} when
// the page shows another watch; {"ambient": true} when it dims the screen; {"accessibility": "ReduceMotion,HighContrast"},
// all the settings that are on, when one is switched; or {"permissions": "Denied"} when it picks what the user answers.
internal readonly record struct ClientMessage(
    ClientMessageKind Kind,
    ulong EventHandlerId,
    string Name,
    string? Value,
    PreviewScreen? Screen = null,
    bool IsAmbient = false,
    PreviewAccessibility Accessibility = PreviewAccessibility.None,
    PermissionStatus PermissionAnswer = PermissionStatus.Granted)
{
    // A malformed message is skipped: one bad message must not end the session.
    public static ClientMessage? Parse(ReadOnlySpan<byte> json)
    {
        try
        {
            var reader = new Utf8JsonReader(json);
            using var document = JsonDocument.ParseValue(ref reader);
            var root = document.RootElement;
            if (root.TryGetProperty("applied", out _))
            {
                return new ClientMessage(ClientMessageKind.BatchApplied, 0, "", null);
            }

            if (root.TryGetProperty("failed", out var reason))
            {
                return new ClientMessage(ClientMessageKind.BatchFailed, 0, "", reason.ToString());
            }

            if (root.TryGetProperty("route", out var route))
            {
                return new ClientMessage(ClientMessageKind.Route, 0, "", route.GetString() ?? "");
            }

            if (root.TryGetProperty("screen", out var screen))
            {
                var parsed = PreviewScreen.Create(
                    screen.GetProperty("width").GetDouble(),
                    screen.GetProperty("height").GetDouble(),
                    screen.GetProperty("density").GetDouble(),
                    screen.GetProperty("isRound").GetBoolean());
                return parsed is null ? null : new ClientMessage(ClientMessageKind.Screen, 0, "", null, parsed);
            }

            if (root.TryGetProperty("ambient", out var ambient))
            {
                return new ClientMessage(ClientMessageKind.Ambient, 0, "", null, IsAmbient: ambient.GetBoolean());
            }

            if (root.TryGetProperty("accessibility", out var names))
            {
                var accessibility = PreviewWatch.ParseAccessibility(names.GetString());
                return accessibility is null ? null : new ClientMessage(ClientMessageKind.Accessibility, 0, "", null, Accessibility: accessibility.Value);
            }

            if (root.TryGetProperty("permissions", out var answer))
            {
                var permissionAnswer = PreviewWatch.ParsePermissionAnswer(answer.GetString());
                return permissionAnswer is null ? null : new ClientMessage(ClientMessageKind.Permissions, 0, "", null, PermissionAnswer: permissionAnswer.Value);
            }

            if (!root.TryGetProperty("id", out var id) || !root.TryGetProperty("name", out var name))
            {
                return null;
            }

            var value = root.TryGetProperty("value", out var valueElement) && valueElement.ValueKind == JsonValueKind.String
                ? valueElement.GetString()
                : null;
            return new ClientMessage(ClientMessageKind.Event, id.GetUInt64(), name.GetString() ?? "", value);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return null;
        }
    }
}

// One run of the app for one client (a preview page or a live host): a new instance of the app with the preview's
// stand-ins for the watch APIs, its messages queued in order for the client, and the client's events dispatched.
internal sealed class AppRun : IAsyncDisposable
{
    private readonly Channel<SessionMessage> _outgoing = Channel.CreateUnbounded<SessionMessage>(
        new UnboundedChannelOptions { SingleReader = true });
    private readonly WatchiousApp _app;
    private readonly SessionHost _host;
    private readonly PreviewWatch _watch;
    private readonly SemaphoreSlim _screenLock = new(1, 1);

    private AppRun(Func<WatchiousApp> createApp, PreviewWatch watch, TimeSpan? sessionDuration)
    {
        _watch = watch;
        var culture = CultureInfo.CurrentCulture;
        var uiCulture = CultureInfo.CurrentUICulture;
        UseWatchLanguage();
        try
        {
            using (WatchiousPlatform.ConfigureServices(services => PreviewEssentials.AddTo(services, watch, sessionDuration)))
            {
                _app = createApp();
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = uiCulture;
        }

        _host = new SessionHost(_outgoing.Writer);
    }

    public ChannelReader<SessionMessage> Outgoing => _outgoing.Reader;

    // Neither the start nor a handler is awaited, as on the watch hosts: the client's messages are read on, so a page
    // whose OnInitializedAsync keeps running, or a handler that waits for a later click, can't hold up the clicks or
    // the end of the run, which disposes the app. The start runs on the thread pool, as the first render runs the
    // pages' synchronous OnInitialized, which mustn't hold up the request that started the run.
    public static AppRun Start(Func<WatchiousApp> createApp, PreviewWatch watch, TimeSpan? sessionDuration)
    {
        var run = new AppRun(createApp, watch, sessionDuration);
        _ = run.ObserveAsync(() => Task.Run(() => run._app.StartAsync(run._host)));
        return run;
    }

    public void Receive(ReadOnlySpan<byte> json)
    {
        var message = ClientMessage.Parse(json);
        if (message is null)
        {
            return;
        }

        var received = message.Value;
        switch (received.Kind)
        {
            case ClientMessageKind.BatchApplied:
                _host.BatchApplied();
                break;
            case ClientMessageKind.BatchFailed:
                _host.BatchFailed(received.Value ?? "");
                break;
            case ClientMessageKind.Route:
                OpenRoute(received.Value ?? "");
                break;
            case ClientMessageKind.Screen when received.Screen is not null:
                _ = ObserveAsync(() => ShowOnAsync(received.Screen.Value));
                break;
            case ClientMessageKind.Ambient:
                _ = ObserveAsync(() =>
                {
                    _watch.IsAmbient = received.IsAmbient;
                    return Task.CompletedTask;
                });
                break;
            case ClientMessageKind.Accessibility:
                _ = ObserveAsync(() =>
                {
                    _watch.Accessibility = received.Accessibility;
                    return Task.CompletedTask;
                });
                break;
            case ClientMessageKind.Permissions:
                _watch.PermissionAnswer = received.PermissionAnswer;
                break;
            default:
                _ = ObserveAsync(() => _app.DispatchEventAsync(received.EventHandlerId, received.Name, received.Value));
                break;
        }
    }

    public void OpenRoute(string route)
    {
        _ = ObserveAsync(() => _app.OpenRouteAsync(route));
    }

    public void ReportError(Exception exception)
    {
        _app.ReportError(exception);
    }

    // The open pages again on another screen, created anew: a page may read the screen's size only once, as it never changes on
    // a watch.
    private async Task ShowOnAsync(PreviewScreen screen)
    {
        Task start;
        await _screenLock.WaitAsync();
        try
        {
            if (_watch.Screen == screen)
            {
                return;
            }

            await _app.DetachAsync(_host);
            _watch.Screen = screen;
            _host.Reset();
            start = _app.StartAsync(_host);
        }
        finally
        {
            _screenLock.Release();
        }

        // Outside the lock: it completes only once the pages' OnInitializedAsync have.
        await start;
    }

    // No more messages: the client is gone, so nothing will confirm the batches it hasn't.
    public void Complete()
    {
        _host.ReleasePendingBatches();
        _outgoing.Writer.TryComplete();
    }

    public async ValueTask DisposeAsync()
    {
        Complete();
        await _app.DisposeAsync();
    }

    private async Task ObserveAsync(Func<Task> action)
    {
        UseWatchLanguage();
        try
        {
            await action();
        }
        catch (Exception exception)
        {
            _app.ReportError(exception);
        }
    }

    // For the current method and what it starts: other runs in this process can have other languages.
    private void UseWatchLanguage()
    {
        if (_watch.Language is null)
        {
            return;
        }

        CultureInfo.CurrentCulture = _watch.Language;
        CultureInfo.CurrentUICulture = _watch.Language;
    }

    // Renders run on the renderer's dispatcher while the client is sent its messages on its own; the channel keeps the
    // batches in their order.
    private sealed class SessionHost(ChannelWriter<SessionMessage> writer) : IWatchiousHost
    {
        // The batches the client hasn't confirmed yet, oldest first. Blazor keeps the event handlers a batch replaces
        // until its task completes, so a click the client sent before it applied the batch still finds its handler.
        private readonly ConcurrentQueue<TaskCompletionSource> _pendingBatches = new();

        public Task ApplyPatches(ReadOnlySpan<byte> patches)
        {
            var applied = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _pendingBatches.Enqueue(applied);
            if (!writer.TryWrite(new SessionMessage(patches.ToArray(), IsText: false)))
            {
                ReleasePendingBatches();
            }

            return applied.Task;
        }

        // The next batch builds the client's tree from nothing.
        public void Reset()
        {
            writer.TryWrite(new SessionMessage("{\"status\":\"reset\"}"u8.ToArray(), IsText: true));
        }

        public void BatchApplied()
        {
            if (_pendingBatches.TryDequeue(out var applied))
            {
                applied.TrySetResult();
            }
        }

        public void BatchFailed(string error)
        {
            if (_pendingBatches.TryDequeue(out var applied))
            {
                applied.TrySetException(new InvalidOperationException(error));
            }
        }

        public void ReleasePendingBatches()
        {
            while (_pendingBatches.TryDequeue(out var applied))
            {
                applied.TrySetResult();
            }
        }

        public void ReportError(Exception exception)
        {
            var json = JsonSerializer.Serialize(new Dictionary<string, string> { ["error"] = exception.ToString() });
            writer.TryWrite(new SessionMessage(Encoding.UTF8.GetBytes(json), IsText: true));
        }
    }
}
