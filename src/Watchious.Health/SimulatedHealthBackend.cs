using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

// The health sensors of the preview's and live mode's watch, which measure the user that the page moves (ISimulatedWatch). It has the
// permissions, the workouts and the metrics of the platform it stands in for. A workout ends with the app.
internal sealed class SimulatedHealthBackend(ISimulatedWatch watch, IPermissions permissions, IAppInfo appInfo, ILogger<SimulatedHealthBackend> logger)
    : IHealthBackend, IHeartRateBackend, IDisposable
{
    public const string WorkoutAccess = "Workouts";
    private const string HeartRateAccess = "HeartRate";
    private const string BackgroundAccess = "HealthInBackground";

    private static readonly TimeSpan MeasureInterval = TimeSpan.FromSeconds(1);
    // How often an Apple Watch records the heart rate without a workout, about. The simulated one saves the steps as often.
    public static readonly TimeSpan RecordInterval = TimeSpan.FromMinutes(5);
    // Much more often than a watch does, so that nobody has to wait for an hour.
    private static readonly TimeSpan BackgroundInterval = TimeSpan.FromSeconds(10);
    private const int BackgroundCount = 6;

    // Where the watch tells how far and where the user goes.
    private static readonly HashSet<ExerciseType> MovingTypes =
    [
        ExerciseType.AlpineSkiing, ExerciseType.Biking, ExerciseType.CrossCountrySkiing, ExerciseType.Golf, ExerciseType.Hiking,
        ExerciseType.HorseRiding, ExerciseType.InlineSkating, ExerciseType.Paddling, ExerciseType.RollerSkating, ExerciseType.Rowing,
        ExerciseType.Running, ExerciseType.Skating, ExerciseType.Skiing, ExerciseType.Snowboarding, ExerciseType.Snowshoeing,
        ExerciseType.SwimmingOpenWater, ExerciseType.SwimmingPool, ExerciseType.Walking,
    ];

    private static readonly HashSet<ExerciseType> PausedTypes = [ExerciseType.Biking, ExerciseType.Hiking, ExerciseType.Running, ExerciseType.Walking];

    private static readonly WorkoutCapabilities WearOSCapabilities = ExerciseTypes.GetCapabilities(Enum.GetValues<ExerciseType>().ToDictionary(
        type => type,
        type => new WatchExercise(
            MovingTypes.Contains(type) ? Enum.GetValues<WorkoutMetric>() : [WorkoutMetric.HeartRate, WorkoutMetric.EnergyBurned],
            PausedTypes.Contains(type))));

    private readonly Lock _lock = new();
    private readonly SimulatedDailyTotals _today = new(watch);
    private readonly SimulatedHealthRecords _records = new(watch, appInfo.PackageName);
    private volatile IDisposable? _workout;
    private bool _isSaved;
    private IReadOnlyCollection<WorkoutMetric> _metrics = [];
    private bool _isPaused;
    private bool _pausesAutomatically;
    private bool _isPausedAutomatically;
    private DateTimeOffset _lastTime;
    private double _lastDistance;
    private double _distance;
    private double _energyBurned;
    private IDisposable? _heartRate;
    private DateTimeOffset _lastRecordTime;
    private IDisposable? _background;

    public bool IsSupported => true;

    public bool KeepsWorkouts => false;

    public string PlatformName => watch.IsAppleWatch ? "watchOS" : "Wear OS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes => watch.IsAppleWatch ? HealthDataTypes.WithRecords : HealthDataTypes.All;

    public HealthDataSdk DataSdk => watch.IsAppleWatch ? HealthDataSdk.AppleHealthKit : HealthDataSdk.GoogleHealthServices;

    public string? DataOrigin => appInfo.PackageName;

    public IHeartRateBackend HeartRate => this;

    public IDailyTotalsBackend Today => _today;

    public IHealthRecordsBackend? Records => watch.IsAppleWatch ? _records : null;

    public IAppleWorkoutBackend? AppleWorkouts => watch.IsAppleWatch ? _records.Workouts : null;

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    public Action<IReadOnlyList<Location>>? LocationsReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    // As HealthKitBackend and WearOSHealthBackend.
    public HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission)
    {
        if (watch.IsAppleWatch && permission.PermissionType == PermissionType.Read)
        {
            return HealthPermissionStatus.Undisclosed;
        }

        return watch.IsAllowed(ToAccess(permission)) switch
        {
            true => HealthPermissionStatus.Granted,
            null when watch.IsAppleWatch => HealthPermissionStatus.NotDetermined,
            _ => HealthPermissionStatus.Denied,
        };
    }

    public Task<PermissionAnswer> RequestPermissionsAsync(
        IReadOnlyList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken)
    {
        // A workout shows the heart rate, so asking for workouts asks for that too.
        var asked = permissions
            .SelectMany(permission => permission.HealthDataType == HealthDataType.ExerciseSession
                ? [WorkoutAccess, HeartRateAccess]
                : new[] { ToAccess(permission) })
            .Distinct();
        var isScreenShown = asked.Count(watch.Ask) > 0;
        if (!canRequestBackgroundRead || watch.IsAppleWatch)
        {
            return Task.FromResult(new PermissionAnswer(isScreenShown));
        }

        if (watch.IsAllowed(HeartRateAccess) == true)
        {
            isScreenShown |= watch.Ask(BackgroundAccess);
        }

        var background = watch.IsAllowed(BackgroundAccess) == true ? HealthPermissionStatus.Granted : HealthPermissionStatus.Denied;
        return Task.FromResult(new PermissionAnswer(isScreenShown, background));
    }

    // The preview doesn't know the project's properties for the watches.
    public void EnsureBackgroundReadDeclared()
    {
    }

    public bool OpenPermissionSettings()
    {
        if (watch.IsAppleWatch)
        {
            return false;
        }

        appInfo.ShowSettingsUI();
        return true;
    }

    public async Task<bool> RequestRoutePermissionAsync(CancellationToken cancellationToken)
    {
        var location = await permissions.RequestAsync<Permissions.LocationWhenInUse>().WaitAsync(cancellationToken);
        return location == PermissionStatus.Granted;
    }

    public Task<WorkoutCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(watch.IsAppleWatch ? HealthKitActivityTypes.Capabilities : WearOSCapabilities);
    }

    public async Task StartWorkoutAsync(string workoutId, ActivityType activityType, WorkoutOptions options)
    {
        var capabilities = await GetCapabilitiesAsync();
        if (!capabilities.IsSupported(activityType))
        {
            throw WorkoutStartException.ForActivityType(activityType);
        }

        if (options.PauseAutomatically && !capabilities.CanPauseAutomatically(activityType))
        {
            throw WorkoutStartException.ForAutomaticPause(activityType);
        }

        if (watch.IsAllowed(WorkoutAccess) != true)
        {
            throw new WorkoutStartException(
                WorkoutStartError.MissingPermission,
                $"The user hasn't allowed workouts. Ask with {nameof(IHealthService.RequestPermissions)} for {nameof(HealthDataType)}.{nameof(HealthDataType.ExerciseSession)}.");
        }

        var metrics = capabilities.GetMetrics(activityType).ToHashSet();
        if (options.RecordRoute)
        {
            await EnsureRouteAllowedAsync(activityType, metrics);
        }
        else
        {
            metrics.Remove(WorkoutMetric.Route);
        }

        if (watch.IsAllowed(HeartRateAccess) != true)
        {
            metrics.Remove(WorkoutMetric.HeartRate);
            logger.LogWarning("The workout has no heart rate, because the user hasn't allowed it.");
        }

        lock (_lock)
        {
            _metrics = metrics;
            _isPaused = false;
            _pausesAutomatically = options.PauseAutomatically;
            _isSaved = options.SaveInHealth;
            _isPausedAutomatically = false;
            _distance = 0;
            _energyBurned = 0;
            _lastTime = watch.Clock.GetUtcNow();
            _lastDistance = watch.ReadUser().Distance;
            _workout?.Dispose();
            _records.Workouts.Start(workoutId, activityType, AddUpNow);
            _workout = watch.Every(MeasureInterval, MeasureWorkout);
        }
    }

    private async Task EnsureRouteAllowedAsync(ActivityType activityType, HashSet<WorkoutMetric> metrics)
    {
        if (!metrics.Contains(WorkoutMetric.Route))
        {
            throw WorkoutStartException.ForRoute(activityType);
        }

        var location = await permissions.CheckStatusAsync<Permissions.LocationWhenInUse>();
        if (location == PermissionStatus.Disabled)
        {
            throw WorkoutStartException.ForLocationTurnedOff();
        }

        if (location != PermissionStatus.Granted)
        {
            throw WorkoutStartException.ForMissingLocationPermission();
        }
    }

    public Task<LapSummary?> MarkLapAsync()
    {
        return Task.FromResult<LapSummary?>(null);
    }

    public Task PauseWorkoutAsync()
    {
        Pause(isAutomatic: false);
        return Task.CompletedTask;
    }

    private void Pause(bool isAutomatic)
    {
        lock (_lock)
        {
            AddUp(watch.ReadUser());
            _isPaused = true;
            _isPausedAutomatically = isAutomatic;
        }

        WorkoutStateChanged?.Invoke(WorkoutSessionState.Paused, watch.Clock.GetUtcNow());
    }

    public Task ResumeWorkoutAsync()
    {
        Resume();
        return Task.CompletedTask;
    }

    private void Resume()
    {
        lock (_lock)
        {
            // What the user did during the pause doesn't count.
            _lastTime = watch.Clock.GetUtcNow();
            _lastDistance = watch.ReadUser().Distance;
            _isPaused = false;
            _isPausedAutomatically = false;
        }

        WorkoutStateChanged?.Invoke(WorkoutSessionState.Running, watch.Clock.GetUtcNow());
    }

    public Task EndWorkoutAsync()
    {
        AddUpNow();
        _records.Workouts.End(_isSaved);
        lock (_lock)
        {
            _workout?.Dispose();
            _workout = null;
        }

        return Task.CompletedTask;
    }

    public Task<bool> RecoverWorkoutAsync(WorkoutOptions options)
    {
        return Task.FromResult(_workout is not null);
    }

    public void SendToPhone(byte[] data)
    {
    }

    public void Detach()
    {
    }

    public Task StartAsync(Action<MeasuredHeartRate> received)
    {
        // An Apple Watch tells only that the user wasn't asked.
        var isAllowed = watch.IsAllowed(HeartRateAccess);
        if (isAllowed is null || !watch.IsAppleWatch && isAllowed == false)
        {
            throw new PermissionException("The user hasn't allowed the heart rate. Ask with IHealthService.RequestPermissions and HealthDataType.HeartRate.");
        }

        lock (_lock)
        {
            _lastRecordTime = default;
            _heartRate?.Dispose();
            _heartRate = watch.Every(MeasureInterval, () => MeasureHeartRate(received));
        }

        return Task.CompletedTask;
    }

    public Task StopAsync()
    {
        lock (_lock)
        {
            _heartRate?.Dispose();
            _heartRate = null;
        }

        return Task.CompletedTask;
    }

    public Task StartInBackgroundAsync(Func<IReadOnlyList<MeasuredHeartRate>, Task> received)
    {
        var isAllowed = watch.IsAllowed(HeartRateAccess) == true && (watch.IsAppleWatch || watch.IsAllowed(BackgroundAccess) == true);
        lock (_lock)
        {
            if (!isAllowed || _background is not null)
            {
                return Task.CompletedTask;
            }

            var samples = new List<MeasuredHeartRate>();
            _background = watch.Every(BackgroundInterval, () =>
            {
                samples.Add(new MeasuredHeartRate(watch.ReadUser().HeartRate, watch.Clock.GetUtcNow(), IsLive: false));
                if (samples.Count == BackgroundCount)
                {
                    _ = received([.. samples]);
                    samples.Clear();
                }
            });
        }

        return Task.CompletedTask;
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _workout?.Dispose();
            _heartRate?.Dispose();
            _background?.Dispose();
        }

        _today.Dispose();
    }

    private void MeasureWorkout()
    {
        var user = watch.ReadUser();
        var time = watch.Clock.GetUtcNow();
        IReadOnlyCollection<WorkoutMetric> metrics;
        Dictionary<WorkoutMetric, double> values;
        PauseOrResume(user);
        lock (_lock)
        {
            if (_workout is null || _isPaused)
            {
                return;
            }

            AddUp(user);
            metrics = _metrics;
            values = new Dictionary<WorkoutMetric, double>
            {
                [WorkoutMetric.EnergyBurned] = _energyBurned,
                [WorkoutMetric.Distance] = _distance,
                [WorkoutMetric.Speed] = user.Speed,
            };
        }

        if (metrics.Contains(WorkoutMetric.HeartRate))
        {
            HeartRateReceived?.Invoke(user.HeartRate, time);
        }

        _records.Workouts.ReportNewZone();

        if (metrics.Contains(WorkoutMetric.Route) && user.Location is not null)
        {
            LocationsReceived?.Invoke([user.Location]);
        }

        MetricsReceived?.Invoke(values.Where(value => metrics.Contains(value.Key)).ToDictionary());
    }

    private void PauseOrResume(SimulatedUser user)
    {
        bool isPaused;
        bool isPausedAutomatically;
        lock (_lock)
        {
            if (_workout is null || !_pausesAutomatically)
            {
                return;
            }

            isPaused = _isPaused;
            isPausedAutomatically = _isPausedAutomatically;
        }

        if (!isPaused && user.Speed == 0)
        {
            Pause(isAutomatic: true);
        }
        else if (isPausedAutomatically && user.Speed > 0)
        {
            Resume();
        }
    }

    private void AddUpNow()
    {
        lock (_lock)
        {
            if (_workout is not null && !_isPaused)
            {
                AddUp(watch.ReadUser());
            }
        }
    }

    // Called within the lock. The distance and the energy since the last time.
    private void AddUp(SimulatedUser user)
    {
        // In kilocalories per minute. Wear OS includes what the user burns without any activity.
        const double basalRate = 1.2;
        var time = watch.Clock.GetUtcNow();
        var rate = Math.Max(0, user.HeartRate - 60) / 10 + (watch.IsAppleWatch ? 0 : basalRate);
        var duration = time - _lastTime;
        var energy = rate * duration.TotalMinutes;
        var distance = user.Distance - _lastDistance;
        _energyBurned += energy;
        _distance += distance;
        _records.Workouts.Add(duration, distance, energy, _metrics.Contains(WorkoutMetric.HeartRate) ? user.HeartRate : null);
        _lastTime = time;
        _lastDistance = user.Distance;
    }

    private void MeasureHeartRate(Action<MeasuredHeartRate> received)
    {
        var time = watch.Clock.GetUtcNow();
        var isLive = !watch.IsAppleWatch || _workout is not null;
        if (!isLive && time - _lastRecordTime < RecordInterval)
        {
            return;
        }

        _lastRecordTime = time;
        if (watch.IsAllowed(HeartRateAccess) == true)
        {
            received(new MeasuredHeartRate(watch.ReadUser().HeartRate, time, isLive));
        }
    }

    // Wear OS has one permission for all but the heart rate.
    private string ToAccess(HealthPermissionDto permission)
    {
        var dataType = permission.HealthDataType;
        var record = permission.PermissionType == PermissionType.Write ? HealthRecordTypes.FindWritable(dataType) : null;
        if (record is not null)
        {
            return SimulatedHealthRecords.ToWriteAccess(record.Value);
        }

        if (dataType == HealthDataType.HeartRate)
        {
            return HeartRateAccess;
        }

        return watch.IsAppleWatch && dataType != HealthDataType.ExerciseSession ? dataType.ToString() : WorkoutAccess;
    }
}
