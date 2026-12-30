using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

// What each platform implements under HealthService.
internal interface IHealthBackend
{
    bool IsSupported { get; }

    // Whether a workout runs on without the app, so that what it measured is kept for the app's next start.
    bool KeepsWorkouts { get; }

    string PlatformName { get; }

    IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; }

    HealthDataSdk DataSdk { get; }

    // The app's own identifier (package name / bundle identifier), which Kebechet.Maui.Health puts in DataOrigin.
    string? DataOrigin { get; }

    IHeartRateBackend HeartRate { get; }

    IDailyTotalsBackend Today { get; }

    // Null on a watch that keeps none.
    IHealthRecordsBackend? Records { get; }

    // Null on any watch but Apple's.
    IAppleWorkoutBackend? AppleWorkouts { get; }

    // Each permission is one read or one write.
    HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission);

    Task<PermissionAnswer> RequestPermissionsAsync(
        IReadOnlyList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken);

    // Throws InvalidOperationException, with what to add, when the app may not ask to read in the background.
    void EnsureBackgroundReadDeclared();

    // Whether the watch has a screen for the app's permissions and opened it.
    bool OpenPermissionSettings();

    Task<WorkoutCapabilities> GetCapabilitiesAsync();

    // Whether the user allows it. Throws InvalidOperationException, with what to add, when the app may not ask.
    Task<bool> RequestRoutePermissionAsync(CancellationToken cancellationToken);

    // Throws WorkoutStartException when the watch refuses, and InvalidOperationException for a route in an app that hasn't
    // declared any. The id is the WorkoutSession's, by which the watch's own record of the workout can be found later.
    Task StartWorkoutAsync(string workoutId, ActivityType activityType, WorkoutOptions options);

    // Ends the lap in the watch's own record of the workout, if it keeps laps. What it measured during it, or null when it doesn't tell.
    Task<LapSummary?> MarkLapAsync();

    // Asks the watch, which answers with WorkoutStateChanged.
    Task PauseWorkoutAsync();

    Task ResumeWorkoutAsync();

    Task EndWorkoutAsync();

    // Reattaches to a workout of this app that the platform still runs, and tells whether there is one: after the app was
    // closed or restarted, and when ending one failed. The callbacks are set before. The options are those it started with, as
    // far as they still matter: RecordRoute, SaveInHealth and MirrorToPhone.
    Task<bool> RecoverWorkoutAsync(WorkoutOptions options);

    // For the phone app that mirrors the running workout (WorkoutOptions.MirrorToPhone), if it is in reach.
    void SendToPhone(byte[] data);

    // The app goes away while the workout runs on: no more updates, and the workout isn't ended.
    void Detach();

    // Set by HealthService before a workout starts, as are the others.
    Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    // The end of everything that the watch measured at once, with the values other than the heart rate, which came just before.
    // Totals count from the workout's start.
    Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    // The oldest first.
    Action<IReadOnlyList<Location>>? LocationsReceived { get; set; }

    // Paused or Running, also when the watch paused or resumed the workout on its own.
    Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    // The workout ended: through EndWorkoutAsync, or on its own when another app's workout took over or the session failed.
    Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }
}

// BackgroundReadStatus is null when it wasn't asked for, and on a watch without such a permission.
internal readonly record struct PermissionAnswer(bool IsScreenShown, HealthPermissionStatus? BackgroundReadStatus = null);

// A workout outlives the app: the platform keeps it running (HealthKit's session keeps the app running in the
// background; on Wear OS a foreground service does, with an ongoing activity that brings the user back), and the next
// HealthService picks it up again from what the store kept (https://github.com/Kebechet/Watchious/issues/13).
internal sealed class HealthService : IHealthService, IHealthWorkoutService, IDisposable
{
    // How often a running workout is saved: an app that is killed loses at most this much of it.
    private static readonly TimeSpan SaveInterval = TimeSpan.FromSeconds(30);

    // In meters. What Apple says to leave out of a route: https://developer.apple.com/documentation/healthkit/creating-a-workout-route
    private const double MaxInaccuracy = 50;

    private readonly IHealthBackend _backend;
    private readonly IDeviceInfo? _device;
    private readonly HealthPermissions _permissions;
    private readonly WatchEvents _events;
    private readonly EndedWorkouts _endedWorkouts;
    private readonly HeartRateService _heartRate;
    private readonly DailyTotalsService _today;
    private readonly HealthRecordsService _records;
    private readonly IWorkoutStore? _store;
    private readonly RouteFiles? _routes;
    private readonly TimeProvider _timeProvider;
    private readonly Task _recovery;
    private readonly Lock _lock = new();
    // Held while the store is written or cleared, and taken before _lock: a save must not bring a finished workout back.
    private readonly Lock _storeLock = new();
    private WorkoutSession? _session;
    // Completes at the next change of the session's state, and when the session ends.
    private TaskCompletionSource _stateChange = NewStateChange();
    // While the backend starts or ends the workout: what the platform tells of its end waits in _platformEnd.
    private bool _isStarting;
    private bool _isEnding;
    private WorkoutEnd? _platformEnd;
    private bool _isDisposed;
    private WorkoutMetrics _metrics = new();
    private readonly SpeedMeter _speedMeter;
    // Then _speedMeter isn't needed.
    private bool _isSpeedMeasured;
    // The running workout's, after a restart of the app only as far as the store keeps them.
    private WorkoutOptions _options = WorkoutOptions.Default;
    private List<Location> _route = [];
    // How many of them _routes has, changed only within _storeLock.
    private int _savedLocationCount;
    private HeartRateStats _heartRates;
    private List<WorkoutLap> _laps = [];
    // Of the lap that isn't over yet.
    private HeartRateStats _lapHeartRates;
    private readonly SemaphoreSlim _lapMark = new(1);
    private WorkoutGoals _goals = new(WorkoutOptions.Default.Goals);
    // For the next goal in time, while the workout runs.
    private ITimer? _goalTimer;
    // watchOS never disposes the app, and a crash skips Dispose, so the summary so far is saved as it grows.
    private ITimer? _saveTimer;

    public HealthService(
        IHealthBackend backend,
        WatchEvents events,
        EndedWorkouts endedWorkouts,
        HeartRateService heartRate,
        DailyTotalsService today,
        IWorkoutStore? store = null,
        RouteFiles? routes = null,
        TimeProvider? timeProvider = null,
        IDeviceInfo? device = null)
    {
        _backend = backend;
        _device = device;
        _permissions = new HealthPermissions(backend);
        _events = events;
        _endedWorkouts = endedWorkouts;
        _heartRate = heartRate;
        _today = today;
        _records = new HealthRecordsService(backend);
        _store = store;
        _routes = routes;
        _timeProvider = timeProvider ?? TimeProvider.System;
        _speedMeter = new SpeedMeter(_timeProvider);
        _recovery = store is null ? Task.CompletedTask : RecoverAsync(store);
        _ = _endedWorkouts.DeliverAsync();
        _ = _heartRate.FollowInBackgroundAsync();
    }

    // How long Pause and Resume wait for the watch to say that it happened.
    public TimeSpan StateChangeTime { get; set; } = TimeSpan.FromSeconds(10);

    public event EventHandler<HeartRateSample>? HeartRateReceived;

    public event EventHandler<WorkoutMetrics>? MetricsReceived;

    public event EventHandler<Location>? LocationReceived;

    public event EventHandler<WorkoutLap>? LapEnded;

    public event EventHandler<WorkoutGoalReached>? GoalReached;

    public event EventHandler<WorkoutSession>? StateChanged;

    public event EventHandler<WorkoutEndedEventArgs>? WorkoutEnded
    {
        add => _endedWorkouts.Ended += value;
        remove => _endedWorkouts.Ended -= value;
    }

    public bool IsSupported => _backend.IsSupported;

    public IHealthWorkoutService Activity => this;

    public IHeartRateService HeartRate => _heartRate;

    public IDailyTotalsService Today => _today;

    public async Task<RequestPermissionResult> RequestPermissions(
        IList<HealthPermissionDto> healthPermissions,
        bool canRequestBackgroundReadPermission = false,
        CancellationToken cancellationToken = default)
    {
        var result = await _permissions.RequestAsync(healthPermissions, canRequestBackgroundReadPermission, cancellationToken);
        await _heartRate.FollowInBackgroundAsync();
        return result;
    }

    public Task<IList<HealthPermissionStatusResult>> GetPermissionStatuses(
        IList<HealthPermissionDto> permissions,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(_permissions.GetStatuses(permissions));
    }

    public Task<HealthDataReadResult<TDto>> GetHealthData<TDto>(
        HealthTimeRange timeRange, bool shouldCheckPermissions = true, CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase
    {
        return _records.ReadAsync<TDto>(timeRange, shouldCheckPermissions, cancellationToken);
    }

    public Task<AggregatedReadResult> GetAggregatedHealthData<TDto>(
        HealthTimeRange timeRange, bool shouldCheckPermissions = true, CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase
    {
        return _records.SumUpAsync<TDto>(timeRange, shouldCheckPermissions, cancellationToken);
    }

    public Task<AggregatedIntervalReadResult> GetAggregatedHealthDataByInterval<TDto>(
        HealthTimeRange timeRange,
        TimeSpan interval,
        TimeZoneInfo timeZone,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase
    {
        return _records.SumUpAsync<TDto>(timeRange, interval, timeZone, shouldCheckPermissions, cancellationToken);
    }

    public Task<AggregatedIntervalReadResult> GetAggregatedHealthDataByCalendarPeriod<TDto>(
        HealthTimeRange timeRange,
        CalendarUnit unit,
        int count,
        TimeZoneInfo timeZone,
        bool shouldCheckPermissions = true,
        CancellationToken cancellationToken = default)
        where TDto : HealthMetricBase
    {
        return _records.SumUpAsync<TDto>(timeRange, unit, count, timeZone, shouldCheckPermissions, cancellationToken);
    }

    public Task<WriteHealthDataResult> WriteHealthData<TDto>(
        TDto item, bool shouldCheckPermissions = true, CancellationToken cancellationToken = default)
        where TDto : IHealthWritable
    {
        return _records.SaveAsync<TDto>([item], shouldCheckPermissions, cancellationToken);
    }

    public Task<WriteHealthDataResult> WriteHealthData<TDto>(
        IList<TDto> items, bool shouldCheckPermissions = true, CancellationToken cancellationToken = default)
        where TDto : IHealthWritable
    {
        return _records.SaveAsync(items, shouldCheckPermissions, cancellationToken);
    }

    public Task<DateTime> GetEarliestAccessibleDateTime<TDto>()
        where TDto : HealthMetricBase
    {
        return _records.GetEarliestDateAsync<TDto>();
    }

    public Result<OpenPermissionSettingsError> OpenPermissionSettings()
    {
        try
        {
            return new Result<OpenPermissionSettingsError>
            {
                Error = _backend.IsSupported && _backend.OpenPermissionSettings() ? null : OpenPermissionSettingsError.NotSupported,
            };
        }
        catch (Exception exception)
        {
            return new Result<OpenPermissionSettingsError> { Error = OpenPermissionSettingsError.UnexpectedException, ErrorException = exception };
        }
    }

    public Task<bool> RequestRoutePermission(CancellationToken cancellationToken = default)
    {
        return _backend.RequestRoutePermissionAsync(cancellationToken);
    }

    public Task<WorkoutCapabilities> GetCapabilities()
    {
        return _backend.GetCapabilitiesAsync();
    }

    public async Task<WorkoutSession?> GetActive()
    {
        await _recovery;
        lock (_lock)
        {
            return _session;
        }
    }

    public async Task<WorkoutMetrics?> GetMetrics()
    {
        await _recovery;
        lock (_lock)
        {
            return _session is null ? null : _metrics;
        }
    }

    public async Task<IReadOnlyList<Location>> GetRoute()
    {
        await _recovery;
        lock (_lock)
        {
            return _session is null ? [] : [.. _route];
        }
    }

    public async Task<IReadOnlyList<WorkoutLap>> GetLaps()
    {
        await _recovery;
        lock (_lock)
        {
            return _session is null ? [] : [.. _laps];
        }
    }

    public async Task<bool> IsRunning()
    {
        await _recovery;
        lock (_lock)
        {
            return _session?.State == WorkoutSessionState.Running;
        }
    }

    public async Task<bool> IsPaused()
    {
        await _recovery;
        lock (_lock)
        {
            return _session?.State == WorkoutSessionState.Paused;
        }
    }

    public async Task Start(ActivityType activityType, string? title = null, WorkoutOptions? options = null)
    {
        Swim.EnsureGiven(activityType, options?.Swim, nameof(options));
        options ??= WorkoutOptions.Default;
        if (options.RecordRoute && (options.Place == WorkoutPlace.Indoor || options.Swim?.PoolLengthMeters is not null))
        {
            throw new ArgumentException($"{nameof(WorkoutOptions.RecordRoute)} is for a workout outdoors, where the watch's GPS works.", nameof(options));
        }

        await _recovery;
        WorkoutSession session;
        lock (_lock)
        {
            if (_session is not null)
            {
                throw new InvalidOperationException("A workout is already running; end it first.");
            }

            session = new WorkoutSession(Guid.NewGuid().ToString(), activityType, title, _backend.DataOrigin, _timeProvider.GetUtcNow());
            _session = session;
            _isStarting = true;
            _platformEnd = null;
            _metrics = new WorkoutMetrics();
            _speedMeter.Reset();
            _isSpeedMeasured = false;
            _options = options;
            _route = [];
            _savedLocationCount = 0;
            _heartRates = default;
            _laps = [];
            _lapHeartRates = default;
            _goals = new WorkoutGoals(options.Goals);
        }

        AttachBackend();
        try
        {
            await _backend.StartWorkoutAsync(session.Id, activityType, options);
        }
        catch
        {
            lock (_lock)
            {
                _isStarting = false;
                Release();
            }

            throw;
        }

        WorkoutEnd? platformEnd;
        lock (_lock)
        {
            _isStarting = false;
            platformEnd = _platformEnd;
        }

        Save();
        _events.Raise(StateChanged, this, session);
        if (platformEnd is not null)
        {
            Finish(platformEnd.Reason, platformEnd.Time);
            return;
        }

        CheckTimeGoals();
    }

    public async Task<WorkoutLap> MarkLap()
    {
        await _recovery;
        // A second press waits for the first one's lap.
        await _lapMark.WaitAsync();
        try
        {
            WorkoutSession session;
            lock (_lock)
            {
                session = _isStarting || _session is null ? throw new InvalidOperationException("No workout runs.") : _session;
            }

            var time = _timeProvider.GetUtcNow();
            var summary = await MarkWatchLapAsync();
            WorkoutLap lap;
            lock (_lock)
            {
                if (_session != session)
                {
                    throw new InvalidOperationException("The workout ended.");
                }

                lap = CreateLap(session, summary?.EndTime ?? time, summary);
                _laps.Add(lap);
                _lapHeartRates = default;
            }

            Save();
            _events.Raise(LapEnded, this, lap);
            return lap;
        }
        finally
        {
            _lapMark.Release();
        }
    }

    private async Task<LapSummary?> MarkWatchLapAsync()
    {
        try
        {
            return await _backend.MarkLapAsync().WaitAsync(StateChangeTime, _timeProvider);
        }
        catch (TimeoutException)
        {
            // It hasn't told what it measured. What the package has got since the last lap is good enough.
            return null;
        }
    }

    public Task Pause()
    {
        return ChangeStateAsync(WorkoutSessionState.Running, WorkoutSessionState.Paused, _backend.PauseWorkoutAsync);
    }

    public Task Resume()
    {
        return ChangeStateAsync(WorkoutSessionState.Paused, WorkoutSessionState.Running, _backend.ResumeWorkoutAsync);
    }

    public async Task<WorkoutDto?> End()
    {
        await _recovery;
        lock (_lock)
        {
            if (_session is null)
            {
                return null;
            }

            _isEnding = true;
            _platformEnd = null;
        }

        try
        {
            await _backend.EndWorkoutAsync();
        }
        catch (Exception exception)
        {
            // The watch may have ended the workout just before, or have failed only at saving it. A workout that is over must
            // not stay the running one, which nobody could end any more.
            var platformEnd = await FindPlatformEndAsync();
            if (platformEnd is null)
            {
                throw;
            }

            _events.ReportFailure($"{nameof(IHealthWorkoutService)}.{nameof(End)}", exception);
            return Finish(platformEnd.Reason, platformEnd.Time);
        }
        finally
        {
            lock (_lock)
            {
                _isEnding = false;
            }
        }

        return Finish(WorkoutEndReason.User, _timeProvider.GetUtcNow());
    }

    // A running workout runs on, and the next HealthService picks it up again. Without a store (the desktop preview)
    // nothing could, so there it ends with the app.
    public void Dispose()
    {
        _heartRate.Dispose();
        _today.Dispose();
        bool endWorkout;
        lock (_lock)
        {
            _isDisposed = true;
            DetachBackend();
            endWorkout = _store is null && _session is not null && !_isEnding;
        }

        // A recovery still under way hasn't heard from the workout yet: what is saved stays as it is.
        if (_recovery.IsCompleted)
        {
            Save();
        }

        lock (_lock)
        {
            Release();
        }

        _ = LeaveAsync(endWorkout);
    }

    private async Task LeaveAsync(bool endWorkout)
    {
        try
        {
            // A recovery still under way attaches the backend when it finishes, so it is detached after that.
            await _recovery;
            if (endWorkout)
            {
                await _backend.EndWorkoutAsync();
            }
            else
            {
                _backend.Detach();
            }
        }
        catch (Exception)
        {
            // The app is going away: no one is left to report it to.
        }
        finally
        {
            (_backend as IDisposable)?.Dispose();
        }
    }

    private async Task RecoverAsync(IWorkoutStore store)
    {
        var saved = store.Load();
        if (saved is null)
        {
            return;
        }

        // Before the platform is asked, since it may tell of a pause or the end meanwhile. No one sees the session until the
        // recovery is over.
        lock (_lock)
        {
            List<DateRange> pauses = [.. saved.Pauses.Select(pause => new DateRange(pause.Start, pause.End))];
            _session = new WorkoutSession(saved.Id, saved.ActivityType, saved.Title, _backend.DataOrigin, saved.StartTime, saved.State, pauses);
            _metrics = new WorkoutMetrics { EnergyBurned = saved.EnergyBurned, Distance = saved.Distance };
            _heartRates = new HeartRateStats(saved.HeartRateCount, saved.HeartRateSum, saved.MaxHeartRate, saved.MinHeartRate);
            _laps = saved.Laps ?? [];
            _lapHeartRates = saved.LapHeartRate;
            _goals = new WorkoutGoals(saved.Goals ?? []);
            _options = new WorkoutOptions
            {
                RecordRoute = saved.IsRouteRecorded,
                SaveInHealth = !saved.IsDiscarded,
                MirrorToPhone = saved.IsMirrored,
            };
            _route = saved.IsRouteRecorded ? _routes?.Load(saved.Id) ?? [] : [];
            _savedLocationCount = _route.Count;
        }

        AttachBackend();
        var isRunning = await IsStillRunningAsync();
        lock (_lock)
        {
            // Then the workout, running or not, is the next HealthService's.
            if (_isDisposed)
            {
                return;
            }
        }

        if (!isRunning)
        {
            Finish(WorkoutEndReason.AppStopped, saved.SavedAt > saved.StartTime ? saved.SavedAt : saved.StartTime);
            return;
        }

        CheckTimeGoals();
    }

    private async Task<bool> IsStillRunningAsync()
    {
        try
        {
            return await _backend.RecoverWorkoutAsync(_options);
        }
        catch (Exception)
        {
            return false;
        }
    }

    private async Task<WorkoutEnd?> FindPlatformEndAsync()
    {
        var isStillRunning = await IsStillRunningAsync();
        lock (_lock)
        {
            return _platformEnd ?? (isStillRunning ? null : new WorkoutEnd(WorkoutEndReason.User, _timeProvider.GetUtcNow()));
        }
    }

    private async Task ChangeStateAsync(WorkoutSessionState from, WorkoutSessionState to, Func<Task> request)
    {
        await _recovery;
        var session = RequireSession(from);
        await request();
        while (true)
        {
            Task stateChange;
            lock (_lock)
            {
                if (_session != session)
                {
                    throw new InvalidOperationException("The workout ended.");
                }

                if (session.State == to)
                {
                    return;
                }

                stateChange = _stateChange.Task;
            }

            try
            {
                await stateChange.WaitAsync(StateChangeTime, _timeProvider);
            }
            catch (TimeoutException exception)
            {
                throw new TimeoutException($"The watch still says that the workout is {from.ToString().ToLowerInvariant()}.", exception);
            }
        }
    }

    // What the store keeps between app runs.
    private void Save()
    {
        if (_store is null)
        {
            return;
        }

        lock (_storeLock)
        {
            SavedWorkout? saved;
            lock (_lock)
            {
                saved = _session is null ? null : ToSavedWorkout(_session);
            }

            if (saved is null)
            {
                return;
            }

            try
            {
                _store.Save(saved);
                SaveRoute();
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Then a restarted app can't pick the workout up again; this one still ends it normally.
            }
        }
    }

    // The positions that the route's file doesn't have yet.
    private void SaveRoute()
    {
        lock (_storeLock)
        {
            string? workoutId;
            List<Location> newLocations;
            lock (_lock)
            {
                workoutId = _session?.Id;
                newLocations = _route[_savedLocationCount..];
            }

            if (_routes is null || workoutId is null || newLocations.Count == 0)
            {
                return;
            }

            _routes.Write(workoutId, _savedLocationCount, newLocations);
            _savedLocationCount += newLocations.Count;
        }
    }

    private void ClearStore()
    {
        lock (_storeLock)
        {
            bool isNextRunning;
            lock (_lock)
            {
                isNextRunning = _session is not null;
            }

            if (!isNextRunning)
            {
                _store?.Clear();
            }
        }
    }

    // Called within the lock.
    private SavedWorkout ToSavedWorkout(WorkoutSession session)
    {
        return new SavedWorkout(
            session.Id,
            session.ActivityType,
            session.Title,
            session.StartTime,
            session.State,
            [.. session.PauseIntervals.Select(pause => new SavedPause(pause.Start, pause.End))],
            _heartRates.Count,
            _heartRates.Sum,
            _heartRates.Max,
            _heartRates.Min,
            _timeProvider.GetUtcNow(),
            _metrics.EnergyBurned,
            _metrics.Distance,
            _options.RecordRoute,
            !_options.SaveInHealth,
            _options.MirrorToPhone,
            [.. _laps],
            _lapHeartRates,
            _goals.Save());
    }

    // Called within the lock. The lap from the end of the last one on.
    private WorkoutLap CreateLap(WorkoutSession session, DateTimeOffset endTime, LapSummary? summary = null)
    {
        var startTime = _laps.Count == 0 ? session.StartTime : _laps[^1].EndTime;
        endTime = endTime > startTime ? endTime : startTime;
        return new WorkoutLap
        {
            Number = _laps.Count + 1,
            StartTime = startTime,
            EndTime = endTime,
            ActiveDuration = GetActiveTime(session, startTime, endTime),
            Distance = summary?.Distance ?? GetRest(_metrics.Distance, lap => lap.Distance),
            EnergyBurned = summary?.EnergyBurned ?? GetRest(_metrics.EnergyBurned, lap => lap.EnergyBurned),
            AverageHeartRate = summary?.AverageHeartRate ?? _lapHeartRates.Average,
            MaxHeartRate = summary?.MaxHeartRate ?? _lapHeartRates.Max,
            MinHeartRate = summary?.MinHeartRate ?? _lapHeartRates.Min,
        };
    }

    // What the laps so far don't have of the workout's total.
    private double? GetRest(double? total, Func<WorkoutLap, double?> getValue)
    {
        return total is null ? null : Math.Max(0, total.Value - _laps.Sum(lap => getValue(lap) ?? 0));
    }

    private static TimeSpan GetActiveTime(WorkoutSession session, DateTimeOffset startTime, DateTimeOffset endTime)
    {
        var activeTime = endTime - startTime;
        foreach (var pause in session.PauseIntervals)
        {
            var pauseStart = pause.Start > startTime ? pause.Start : startTime;
            var pauseEnd = pause.End is null || pause.End > endTime ? endTime : pause.End.Value;
            activeTime -= pauseEnd > pauseStart ? pauseEnd - pauseStart : TimeSpan.Zero;
        }

        return activeTime;
    }

    // The goals in time that the user has reached, and the timer for the next one.
    private void CheckTimeGoals()
    {
        IReadOnlyList<WorkoutGoalReached> reached;
        lock (_lock)
        {
            _goalTimer?.Dispose();
            _goalTimer = null;
            if (_session is null || _session.State != WorkoutSessionState.Running)
            {
                return;
            }

            var activeTime = GetActiveTime(_session, _session.StartTime, _timeProvider.GetUtcNow());
            reached = _goals.Update(WorkoutGoalKind.Time, activeTime.TotalSeconds);
            var rest = _goals.GetRest(activeTime);
            if (rest is not null)
            {
                // A timer counts whole milliseconds, and mustn't come before the goal.
                var dueTime = TimeSpan.FromMilliseconds(Math.Clamp(Math.Ceiling(rest.Value.TotalMilliseconds), 1, int.MaxValue));
                _goalTimer = _timeProvider.CreateTimer(_ => CheckTimeGoals(), null, dueTime, Timeout.InfiniteTimeSpan);
            }
        }

        Raise(reached);
    }

    private void Raise(IReadOnlyList<WorkoutGoalReached> reached)
    {
        if (reached.Count > 0)
        {
            // So that an app that starts again doesn't tell the user a second time.
            Save();
        }

        foreach (var goal in reached)
        {
            _events.Raise(GoalReached, this, goal);
        }
    }

    private void AttachBackend()
    {
        _backend.HeartRateReceived = OnHeartRate;
        _backend.MetricsReceived = OnMetrics;
        _backend.LocationsReceived = OnLocations;
        _backend.WorkoutStateChanged = OnStateChanged;
        _backend.WorkoutEnded = OnWorkoutEnded;
        _saveTimer = _timeProvider.CreateTimer(_ => Save(), null, SaveInterval, SaveInterval);
    }

    private void DetachBackend()
    {
        _backend.HeartRateReceived = null;
        _backend.MetricsReceived = null;
        _backend.LocationsReceived = null;
        _backend.WorkoutStateChanged = null;
        _backend.WorkoutEnded = null;
        _saveTimer?.Dispose();
        _saveTimer = null;
        _goalTimer?.Dispose();
        _goalTimer = null;
    }

    // Called within the lock.
    private void Release()
    {
        DetachBackend();
        _session = null;
        _stateChange.TrySetResult();
        _stateChange = NewStateChange();
    }

    // Null when the workout has already been finished.
    private WorkoutDto? Finish(WorkoutEndReason reason, DateTimeOffset endTime)
    {
        // For an ended workout that waits until the app's next start.
        try
        {
            SaveRoute();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _events.ReportFailure(nameof(IHealthWorkoutService.WorkoutEnded), exception);
        }

        EndedWorkout ended;
        IReadOnlyList<Location> route;
        lock (_lock)
        {
            if (_session is null)
            {
                return null;
            }

            route = _route;
            // The last lap ends with the workout.
            if (_laps.Count > 0)
            {
                _laps.Add(CreateLap(_session, endTime));
            }

            ended = new EndedWorkout(ToSavedWorkout(_session), reason, endTime, _backend.DataSdk, _backend.DataOrigin)
            {
                Route = route,
                Device = CreateDeviceDetail(),
            };
            _session.End();
            Release();
        }

        // First here, so that a crash in between can't lose it.
        _endedWorkouts.Add(ended);
        ClearStore();
        return ended.ToEventArgs(route).Workout;
    }

    // Health Connect takes a workout without a device for one that the user typed in.
    private DeviceDetail? CreateDeviceDetail()
    {
        return _device is null
            ? null
            : new DeviceDetail { DeviceType = nameof(DeviceIdiom.Watch), Manufacturer = _device.Manufacturer, Model = _device.Model };
    }

    private void OnWorkoutEnded(WorkoutEndReason reason, DateTimeOffset time)
    {
        lock (_lock)
        {
            if (_isStarting || _isEnding)
            {
                _platformEnd = new WorkoutEnd(reason, time);
                return;
            }
        }

        Finish(reason, time);
    }

    private void OnStateChanged(WorkoutSessionState state, DateTimeOffset time)
    {
        WorkoutSession session;
        TaskCompletionSource stateChange;
        lock (_lock)
        {
            if (_session is null || _session.State == state)
            {
                return;
            }

            session = _session;
            if (state == WorkoutSessionState.Paused)
            {
                session.Pause();
                session.PauseIntervals[^1] = new DateRange(time);
            }
            else
            {
                session.Resume();
                session.PauseIntervals[^1].Close(time);
            }

            _speedMeter.Reset();
            _metrics = _metrics with { Speed = null };
            stateChange = _stateChange;
            _stateChange = NewStateChange();
        }

        Save();
        stateChange.TrySetResult();
        _events.Raise(StateChanged, this, session);
        CheckTimeGoals();
    }

    private void OnHeartRate(double beatsPerMinute, DateTimeOffset timestamp)
    {
        lock (_lock)
        {
            if (_session is null)
            {
                return;
            }

            _metrics = _metrics with { HeartRate = beatsPerMinute };
            _heartRates = _heartRates.Add(beatsPerMinute);
            // With the screen off a Wear OS watch sends many at once, also from before the last lap ended.
            if (_laps.Count == 0 || timestamp >= _laps[^1].EndTime)
            {
                _lapHeartRates = _lapHeartRates.Add(beatsPerMinute);
            }
        }

        _events.Raise(HeartRateReceived, this, new HeartRateSample { Timestamp = timestamp, BeatsPerMinute = beatsPerMinute });
    }

    private void OnMetrics(IReadOnlyDictionary<WorkoutMetric, double> values)
    {
        WorkoutMetrics metrics;
        MirroredWorkout? mirrored;
        IReadOnlyList<WorkoutGoalReached> reached;
        lock (_lock)
        {
            if (_session is null)
            {
                return;
            }

            _isSpeedMeasured |= values.ContainsKey(WorkoutMetric.Speed);
            _metrics = _metrics with
            {
                EnergyBurned = Find(values, WorkoutMetric.EnergyBurned) ?? _metrics.EnergyBurned,
                Distance = Find(values, WorkoutMetric.Distance) ?? _metrics.Distance,
                Speed = Find(values, WorkoutMetric.Speed) ?? _metrics.Speed,
            };
            if (!_isSpeedMeasured && _metrics.Distance is not null && _session.State == WorkoutSessionState.Running)
            {
                _metrics = _metrics with { Speed = _speedMeter.Add(_metrics.Distance.Value) };
            }

            metrics = _metrics;
            reached =
            [
                .. _goals.Update(WorkoutGoalKind.Distance, metrics.Distance ?? 0),
                .. _goals.Update(WorkoutGoalKind.EnergyBurned, metrics.EnergyBurned ?? 0),
            ];
            mirrored = _options.MirrorToPhone ? MirroredWorkout.From(_session, metrics) : null;
        }

        if (mirrored is not null)
        {
            _backend.SendToPhone(mirrored.ToJson());
        }

        _events.Raise(MetricsReceived, this, metrics);
        Raise(reached);
        // A Wear OS watch that sleeps wakes the app for a goal, but not for its timers.
        CheckTimeGoals();
    }

    private void OnLocations(IReadOnlyList<Location> locations)
    {
        List<Location> added = [];
        lock (_lock)
        {
            if (_session is null)
            {
                return;
            }

            // The watch may begin with a position from before the workout, and give those from before a pause during it.
            var pauses = _session.PauseIntervals;
            var last = _route.Count == 0 ? _session.StartTime : _route[^1].Timestamp;
            foreach (var location in locations.Where(location => !(location.Accuracy > MaxInaccuracy)))
            {
                var isPaused = pauses.Any(pause => location.Timestamp >= pause.Start && !(location.Timestamp >= pause.End));
                if (location.Timestamp > last && !isPaused)
                {
                    added.Add(location);
                    last = location.Timestamp;
                }
            }

            _route.AddRange(added);
        }

        foreach (var location in added)
        {
            _events.Raise(LocationReceived, this, location);
        }
    }

    private static double? Find(IReadOnlyDictionary<WorkoutMetric, double> values, WorkoutMetric metric)
    {
        return values.TryGetValue(metric, out var value) ? value : null;
    }

    private WorkoutSession RequireSession(WorkoutSessionState state)
    {
        lock (_lock)
        {
            if (_session is null || _session.State != state)
            {
                throw new InvalidOperationException($"No workout is {state.ToString().ToLowerInvariant()}.");
            }

            return _session;
        }
    }

    private static TaskCompletionSource NewStateChange()
    {
        return new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed record WorkoutEnd(WorkoutEndReason Reason, DateTimeOffset Time);
}
