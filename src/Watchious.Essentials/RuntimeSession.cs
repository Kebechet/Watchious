using System.Text.Json.Serialization;

namespace Watchious.Essentials;

// What a session is on every watch. The hosts add how it starts, rings and stops, and call the On methods.
internal abstract class RuntimeSession : IRuntimeSession
{
    // How long a SmartAlarm may run.
    protected static readonly TimeSpan AlarmDuration = TimeSpan.FromMinutes(30);

    // An alarm can come a little early by the watch's clock.
    private static readonly TimeSpan EarlyTolerance = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan DefaultRepeat = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan LongestRepeat = TimeSpan.FromMinutes(1);

    private readonly IServiceProvider _services;
    private readonly WatchEvents _events;
    private readonly TimeProvider _time;
    // The alarm until it ends, for the process that it starts, or that comes after one that crashed while it rang.
    private readonly JsonListFile<RuntimeSessionRequest>? _file;
    private readonly Lock _lock = new();
    private RuntimeSessionRequest? _request;
    private RuntimeSessionState _state;
    private bool _hasRung;

    protected RuntimeSession(IServiceProvider services, WatchEvents events, string? path, TimeProvider? time = null)
    {
        _services = services;
        _events = events;
        _time = time ?? TimeProvider.System;
        _file = path is null ? null : new JsonListFile<RuntimeSessionRequest>(path, RuntimeSessionJsonContext.Default.ListRuntimeSessionRequest);
        _request = _file?.Load().FirstOrDefault();
        _state = _request is null ? RuntimeSessionState.None : RuntimeSessionState.Scheduled;
    }

    public event EventHandler? Expiring;

    public event EventHandler<RuntimeSessionEndedEventArgs>? Ended;

    public abstract RuntimeSessionKind? Kind { get; }

    public RuntimeSessionState State
    {
        get
        {
            lock (_lock)
            {
                DropMissedAlarm();
                return _state;
            }
        }
    }

    // The session that is running or scheduled.
    protected RuntimeSessionRequest? Request
    {
        get
        {
            lock (_lock)
            {
                DropMissedAlarm();
                return _request;
            }
        }
    }

    public async Task StartAsync(RuntimeSessionRequest? request = null)
    {
        request ??= new RuntimeSessionRequest();
        ThrowIfInvalid(request);
        lock (_lock)
        {
            DropMissedAlarm();
            if (_state != RuntimeSessionState.None)
            {
                throw new InvalidOperationException($"The app's session is {(_state == RuntimeSessionState.Running ? "running" : "scheduled")} already, and an app has one at a time. Stop it first.");
            }

            _request = request;
            _state = request.StartAt is null ? RuntimeSessionState.Running : RuntimeSessionState.Scheduled;
            _hasRung = false;
            if (request.StartAt is not null)
            {
                _file?.Save([request]);
            }
        }

        try
        {
            await StartPlatformAsync(request);
        }
        catch
        {
            Reset();
            throw;
        }
    }

    public void Stop()
    {
        if (State != RuntimeSessionState.None)
        {
            StopPlatform();
            OnEnded(RuntimeSessionEndReason.Stopped);
        }
    }

    public void NotifyUser(HapticFeedback haptic = HapticFeedback.Notification, TimeSpan? repeatEvery = null)
    {
        var interval = repeatEvery ?? DefaultRepeat;
        if (interval <= TimeSpan.Zero || interval > LongestRepeat)
        {
            throw new ArgumentOutOfRangeException(nameof(repeatEvery), interval, "An alarm repeats at least once a minute.");
        }

        RuntimeSessionRequest request;
        lock (_lock)
        {
            if (_state != RuntimeSessionState.Running || _request?.StartAt is null)
            {
                throw new InvalidOperationException("Only a SmartAlarm that has started can ring.");
            }

            request = _request;
            _hasRung = true;
        }

        RingPlatform(request, haptic, interval);
    }

    // The alarm starts. One that the app doesn't know, whatever the reason, may not ring.
    public async Task OnStartedAsync()
    {
        bool isExpected;
        lock (_lock)
        {
            if (_state == RuntimeSessionState.Running)
            {
                return;
            }

            isExpected = _state == RuntimeSessionState.Scheduled && _request!.StartAt <= _time.GetUtcNow() + EarlyTolerance;
            if (isExpected)
            {
                _state = RuntimeSessionState.Running;
            }
        }

        if (!isExpected)
        {
            StopPlatform();
            return;
        }

        var isHandled = false;
        await _events.RunAsync(
            async () =>
            {
                // Looked up here rather than injected: a handler may well need IRuntimeSession itself.
                var handler = (IRuntimeSessionHandler?)_services.GetService(typeof(IRuntimeSessionHandler));
                if (handler is not null)
                {
                    await handler.OnStartedAsync(this);
                    isHandled = true;
                }
            },
            $"{nameof(IRuntimeSessionHandler)}.{nameof(IRuntimeSessionHandler.OnStartedAsync)}");
        if (!isHandled)
        {
            RingIfSilent();
        }
    }

    public void OnExpiring()
    {
        _events.Raise(Expiring, this);
        RingIfSilent();
    }

    public void OnEnded(RuntimeSessionEndReason reason)
    {
        if (Reset())
        {
            _events.Raise(Ended, this, new RuntimeSessionEndedEventArgs(reason));
        }
    }

    protected abstract Task StartPlatformAsync(RuntimeSessionRequest request);

    protected abstract void StopPlatform();

    protected abstract void RingPlatform(RuntimeSessionRequest request, HapticFeedback haptic, TimeSpan repeatEvery);

    private void ThrowIfInvalid(RuntimeSessionRequest request)
    {
        if (Kind is null)
        {
            throw new FeatureNotSupportedException("The app names no kind of session: its csproj needs WatchiousRuntimeSession, such as <WatchiousRuntimeSession>Mindfulness</WatchiousRuntimeSession>.");
        }

        if (Kind == RuntimeSessionKind.SmartAlarm != request.StartAt is not null)
        {
            throw new ArgumentException($"A SmartAlarm needs a StartAt, and the other kinds of session can't have one. This app's kind is {Kind}.", nameof(request));
        }

        if (request.StartAt <= _time.GetUtcNow())
        {
            throw new ArgumentOutOfRangeException(nameof(request), request.StartAt, "The StartAt has passed.");
        }
    }

    // The app may have stopped the session, or rung, in its handler.
    private void RingIfSilent()
    {
        lock (_lock)
        {
            if (_state != RuntimeSessionState.Running || _request?.StartAt is null || _hasRung)
            {
                return;
            }
        }

        NotifyUser();
    }

    // The watch was off at its time, or the alarm is from an earlier version of the app, which had another kind of session.
    private void DropMissedAlarm()
    {
        if (_state == RuntimeSessionState.Scheduled
            && (Kind != RuntimeSessionKind.SmartAlarm || _request!.StartAt < _time.GetUtcNow() - AlarmDuration))
        {
            Reset();
        }
    }

    private bool Reset()
    {
        lock (_lock)
        {
            var hadSession = _state != RuntimeSessionState.None;
            _state = RuntimeSessionState.None;
            _request = null;
            _file?.Save([]);
            return hadSession;
        }
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(List<RuntimeSessionRequest>))]
internal sealed partial class RuntimeSessionJsonContext : JsonSerializerContext;
