using System.Collections.Concurrent;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Essentials;
using Watchious.Hosting;

namespace Watchious.Preview;

// What a run of the app sends its client: a batch of patches (protocol v3, exactly as the watch hosts get them), or JSON
// text such as {"error": "..."}.
internal readonly record struct SessionMessage(byte[] Bytes, bool IsText)
{
    public static SessionMessage Error(Exception exception)
    {
        var json = JsonSerializer.Serialize(new Dictionary<string, string> { ["error"] = exception.ToString() });
        return new SessionMessage(Encoding.UTF8.GetBytes(json), IsText: true);
    }
}

internal enum ClientMessageKind
{
    Event,
    BatchApplied,
    BatchFailed,
    Route,
    Screen,
    Settings,
    Notification,
    Phone,
    HardwareButton,
    AppIntent,
    ControlToggle,
    Watch,
}

// What the user did with a notification on the page: a tap when there is no ActionId.
internal sealed record PreviewNotificationAnswer(int Id, string? ActionId, string? Text, bool IsDismissed);

// What the user sends from the phone on the page. Values is a JSON object.
internal sealed record PreviewPhoneMessage(PhoneDelivery Delivery, string Values);

// What a client sends: an event, {"id": 1, "name": "click", "value": null}; {"applied": true} once it shows a batch;
// {"failed": "..."} when it couldn't apply one, with the reason (Value here); {"route": "/detail/7"} for a page to open,
// as a tapped notification does (Value too); {"screen": {"width": 384, "height": 384, "density": 2, "isRound": true}} when
// the page shows another watch; {"settings": {"ambient": "true"}} for the PreviewSettings that its controls change;
// {"notification": {"id": 7, "action": "later", "text": null}}, the user's answer to one;
// {"phone": {"kind": "message", "values": "{\"text\": \"Hello\"}"}} from the phone; {"button": "Stem1"} for a press of an extra button
// (IHardwareButtons); {"appIntent": "start_run"} for one that Siri would run (Value); {"toggle": {"id": "silent", "isOn": true}} for a tap on
// one in the Control Center (IControlToggle; Name and IsOn); or {"watch": {...}} from a live host (LiveWatch).
internal readonly record struct ClientMessage(
    ClientMessageKind Kind,
    ulong EventHandlerId,
    string Name,
    string? Value,
    PreviewScreen? Screen = null,
    IReadOnlyDictionary<string, string>? Settings = null,
    PreviewNotificationAnswer? Notification = null,
    PreviewPhoneMessage? Phone = null,
    HardwareButton? HardwareButton = null,
    bool IsOn = false,
    JsonElement? Watch = null)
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

            if (root.TryGetProperty("settings", out var settings))
            {
                var values = settings.EnumerateObject().ToDictionary(setting => setting.Name, setting => setting.Value.GetString() ?? "");
                return new ClientMessage(ClientMessageKind.Settings, 0, "", null, Settings: values);
            }

            if (root.TryGetProperty("notification", out var notification))
            {
                var answer = new PreviewNotificationAnswer(
                    notification.GetProperty("id").GetInt32(),
                    Text(notification, "action"),
                    Text(notification, "text"),
                    notification.TryGetProperty("isDismissed", out var isDismissed) && isDismissed.GetBoolean());
                return new ClientMessage(ClientMessageKind.Notification, 0, "", null, Notification: answer);
            }

            if (root.TryGetProperty("phone", out var phone))
            {
                var isKnown = Enum.TryParse<PhoneDelivery>(Text(phone, "kind"), ignoreCase: true, out var delivery);
                return isKnown
                    ? new ClientMessage(ClientMessageKind.Phone, 0, "", null, Phone: new PreviewPhoneMessage(delivery, Text(phone, "values") ?? ""))
                    : null;
            }

            if (root.TryGetProperty("button", out var button))
            {
                var isKnown = Enum.TryParse<HardwareButton>(button.GetString(), out var pressed) && Enum.IsDefined(pressed);
                return isKnown ? new ClientMessage(ClientMessageKind.HardwareButton, 0, "", null, HardwareButton: pressed) : null;
            }

            if (root.TryGetProperty("appIntent", out var appIntent))
            {
                return new ClientMessage(ClientMessageKind.AppIntent, 0, "", appIntent.GetString() ?? "");
            }

            if (root.TryGetProperty("toggle", out var toggle))
            {
                return new ClientMessage(ClientMessageKind.ControlToggle, 0, Text(toggle, "id") ?? "", null, IsOn: toggle.GetProperty("isOn").GetBoolean());
            }

            if (root.TryGetProperty("watch", out var watch))
            {
                return new ClientMessage(ClientMessageKind.Watch, 0, "", null, Watch: watch.Clone());
            }

            if (!root.TryGetProperty("id", out var id) || !root.TryGetProperty("name", out var name))
            {
                return null;
            }

            return new ClientMessage(ClientMessageKind.Event, id.GetUInt64(), name.GetString() ?? "", Text(root, "value"));
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException or KeyNotFoundException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, string name)
    {
        return element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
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
    private readonly bool _isForPage;
    private readonly SemaphoreSlim _screenLock = new(1, 1);

    private AppRun(Func<WatchiousApp> createApp, PreviewWatch watch, TimeSpan? sessionDuration, bool isForPage)
    {
        _watch = watch;
        _isForPage = isForPage;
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
        if (isForPage)
        {
            watch.PageMessage += SendText;
        }

        if (watch.Live is not null)
        {
            watch.Live.Called += SendText;
        }
    }

    public ChannelReader<SessionMessage> Outgoing => _outgoing.Reader;

    public PreviewLocalNotifications Notifications => _app.Services.GetRequiredService<PreviewLocalNotifications>();

    public SimulatedWatchFace WatchFace => _app.Services.GetRequiredService<SimulatedWatchFace>();

    public SimulatedShortcuts Shortcuts => _app.Services.GetRequiredService<SimulatedShortcuts>();

    // Neither the start nor a handler is awaited, as on the watch hosts: the client's messages are read on, so a page
    // whose OnInitializedAsync keeps running, or a handler that waits for a later click, can't hold up the clicks or
    // the end of the run, which disposes the app. The start runs on the thread pool, as the first render runs the
    // pages' synchronous OnInitialized, which mustn't hold up the request that started the run. A live host, which isn't a page,
    // gets only what it can do: the rest goes to live mode's page (LivePages).
    public static AppRun Start(Func<WatchiousApp> createApp, PreviewWatch watch, TimeSpan? sessionDuration, bool isForPage)
    {
        var run = new AppRun(createApp, watch, sessionDuration, isForPage);
        // Those that an earlier run scheduled come in this one, whether or not a page of the app asks for ILocalNotifications.
        _ = run.Notifications;
        _ = run.ObserveAsync(() => Task.Run(() => run._app.StartAsync(run._host)));
        return run;
    }

    public void Receive(ReadOnlySpan<byte> json)
    {
        var message = ClientMessage.Parse(json);
        if (message is not null)
        {
            Receive(message.Value);
        }
    }

    public void Receive(ClientMessage received)
    {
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
            case ClientMessageKind.Settings when received.Settings is not null:
                ChangeSettings(_watch.Settings.With(received.Settings));
                break;
            case ClientMessageKind.Notification when received.Notification is not null:
                Observe(() => Answer(received.Notification));
                break;
            case ClientMessageKind.Phone when received.Phone is not null:
                Observe(() => _app.Services.GetRequiredService<SimulatedPhone>().Send(received.Phone.Delivery, received.Phone.Values));
                break;
            case ClientMessageKind.HardwareButton when received.HardwareButton is not null:
                Observe(() => _app.Services.GetRequiredService<PreviewHardwareButtons>().Press(received.HardwareButton.Value));
                break;
            case ClientMessageKind.AppIntent:
                _ = ObserveAsync(() => Shortcuts.PerformAsync(received.Value ?? ""));
                break;
            case ClientMessageKind.ControlToggle:
                _ = ObserveAsync(() => WatchFace.SetToggleAsync(received.Name, received.IsOn));
                break;
            case ClientMessageKind.Watch when received.Watch is not null:
                Observe(() => _watch.Live?.Receive(received.Watch.Value));
                break;
            default:
                _ = ObserveAsync(() => _app.DispatchEventAsync(received.EventHandlerId, received.Name, received.Value));
                break;
        }
    }

    public void ChangeSettings(PreviewSettings settings)
    {
        Observe(() => _watch.Settings = settings);
    }

    public void OpenRoute(string route)
    {
        _ = ObserveAsync(() => _app.OpenRouteAsync(route));
    }

    public void ReportError(Exception exception)
    {
        _app.ReportError(exception);
    }

    private void Answer(PreviewNotificationAnswer answer)
    {
        var route = Notifications.Answer(answer);
        if (route is not null)
        {
            OpenRoute(route);
        }
    }

    private void SendText(byte[] json)
    {
        _outgoing.Writer.TryWrite(new SessionMessage(json, IsText: true));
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
        if (_isForPage)
        {
            _watch.PageMessage -= SendText;
        }

        if (_watch.Live is not null)
        {
            _watch.Live.Called -= SendText;
        }

        await _app.DisposeAsync();
    }

    private void Observe(Action action)
    {
        _ = ObserveAsync(() =>
        {
            action();
            return Task.CompletedTask;
        });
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
            writer.TryWrite(SessionMessage.Error(exception));
        }
    }
}
