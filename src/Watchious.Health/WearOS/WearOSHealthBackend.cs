using System.Diagnostics;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Locations;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.Health.Native;
using Location = Watchious.Essentials.Location;

namespace Watchious.Health.WearOS;

// Wear OS Health Services through the module's Java API (platforms/WearOS/health).
internal sealed class WearOSHealthBackend(
    string? workoutRoute,
    IPermissions appPermissions,
    IRuntimePermissions runtimePermissions,
    IAppInfo appInfo,
    WatchiousTexts texts,
    ILogger<WearOSHealthBackend> logger)
    : Java.Lang.Object, IHealthBackend, WatchiousHealthServices.IListener
{
    // Android 16 replaced BODY_SENSORS and BODY_SENSORS_BACKGROUND with these health permissions:
    // https://developer.android.com/health-and-fitness/health-services/permissions
    private const string ReadHeartRatePermission = "android.permission.health.READ_HEART_RATE";
    private const string ReadInBackgroundPermission = "android.permission.health.READ_HEALTH_DATA_IN_BACKGROUND";
    // Manifest.Permission has it only for Android 14 and later, but an app declares it on all.
    private const string LocationServicePermission = "android.permission.FOREGROUND_SERVICE_LOCATION";

    private readonly WatchiousHealthServices _healthServices = new(
        Application.Context,
        workoutRoute,
        hasOwnApplicationClass: Application.Context.GetType() != typeof(Application));

    public bool IsSupported { get; } = WatchiousHealthServices.IsAvailable(Application.Context);

    public bool KeepsWorkouts => IsSupported;

    public string PlatformName => "Wear OS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = HealthDataTypes.All;

    public HealthDataSdk DataSdk => HealthDataSdk.GoogleHealthServices;

    public string? DataOrigin => Application.Context.PackageName;

    public IHeartRateBackend HeartRate { get; } = new WearOSHeartRate();

    public IDailyTotalsBackend Today { get; } = new WearOSDailyTotals(runtimePermissions);

    public IHealthRecordsBackend? Records => null;

    public IAppleWorkoutBackend? AppleWorkouts => null;

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    public Action<IReadOnlyList<Location>>? LocationsReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    // Android tells only what is granted.
    public HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission)
    {
        return ToStatus(IsGranted(ToAndroidPermission(permission.HealthDataType)));
    }

    public async Task<PermissionAnswer> RequestPermissionsAsync(
        IReadOnlyList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken)
    {
        string[] androidPermissions = [.. permissions.SelectMany(permission => ToRequested(permission.HealthDataType)).Distinct()];
        var isScreenShown = await runtimePermissions.RequestAsync(androidPermissions, cancellationToken);
        var backgroundPermission = GetBackgroundPermission();
        if (!canRequestBackgroundRead || backgroundPermission is null)
        {
            return new PermissionAnswer(isScreenShown);
        }

        // On its own, and only when the app may read at all: Android ignores a request for both at once.
        if (IsGranted(HeartRatePermission))
        {
            var isBackgroundScreenShown = await runtimePermissions.RequestAsync([backgroundPermission], cancellationToken);
            isScreenShown |= isBackgroundScreenShown;
        }

        return new PermissionAnswer(isScreenShown, ToStatus(IsGranted(backgroundPermission)));
    }

    public void EnsureBackgroundReadDeclared()
    {
        var permission = GetBackgroundPermission();
        if (permission is not null && !runtimePermissions.IsDeclared(permission))
        {
            throw new InvalidOperationException(
                $"To read health data in the background, the app's project needs <WatchiousHealthInBackground>true</WatchiousHealthInBackground>, which declares {permission}.");
        }
    }

    public bool OpenPermissionSettings()
    {
        try
        {
            appInfo.ShowSettingsUI();
            return true;
        }
        catch (FeatureNotSupportedException)
        {
            return false;
        }
    }

    public async Task<bool> RequestRoutePermissionAsync(CancellationToken cancellationToken)
    {
        EnsureRouteDeclared();
        var location = await appPermissions.RequestAsync<Permissions.LocationWhenInUse>().WaitAsync(cancellationToken);
        return location == PermissionStatus.Granted;
    }

    // Of the permissions that WatchiousWorkoutRoutes adds, the one that nothing else does.
    private void EnsureRouteDeclared()
    {
        if (!runtimePermissions.IsDeclared(LocationServicePermission))
        {
            throw new InvalidOperationException(
                "To record routes, the app's project needs <WatchiousWorkoutRoutes>true</WatchiousWorkoutRoutes>, which declares the location for its workouts.");
        }
    }

    public async Task<WorkoutCapabilities> GetCapabilitiesAsync()
    {
        if (!IsSupported)
        {
            return new WorkoutCapabilities(new Dictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>>());
        }

        var exerciseTypes = await GetExerciseTypesAsync();
        return ExerciseTypes.GetCapabilities(exerciseTypes);
    }

    public async Task StartWorkoutAsync(string workoutId, ActivityType activityType, WorkoutOptions options)
    {
        if (!IsGranted(Manifest.Permission.ActivityRecognition))
        {
            throw new WorkoutStartException(
                WorkoutStartError.MissingPermission,
                $"The user hasn't allowed workouts ({Manifest.Permission.ActivityRecognition}). Ask with {nameof(IHealthService.RequestPermissions)} for {nameof(HealthDataType)}.{nameof(HealthDataType.ExerciseSession)}.");
        }

        if (options.RecordRoute)
        {
            EnsureRouteAllowed();
        }

        IReadOnlyDictionary<ExerciseType, WatchExercise> exerciseTypes;
        try
        {
            exerciseTypes = await GetExerciseTypesAsync();
        }
        catch (InvalidOperationException exception)
        {
            throw new WorkoutStartException(WorkoutStartError.Failed, exception.Message, exception);
        }

        var exerciseType = ExerciseTypes.Find(activityType, options, exerciseTypes);
        if (exerciseType is null)
        {
            throw WorkoutStartException.ForActivityType(activityType);
        }

        // Health Services refuses an exercise with a metric that the user didn't allow, and Google's guide says to leave it out.
        var exercise = exerciseTypes[exerciseType.Value];
        if (options.PauseAutomatically && !exercise.CanPauseAutomatically)
        {
            throw WorkoutStartException.ForAutomaticPause(activityType);
        }

        var metrics = exercise.Metrics.ToHashSet();
        if (options.RecordRoute && !metrics.Contains(WorkoutMetric.Route))
        {
            throw WorkoutStartException.ForRoute(activityType);
        }

        if (!options.RecordRoute)
        {
            metrics.Remove(WorkoutMetric.Route);
        }

        if (!IsGranted(HeartRatePermission) && metrics.Remove(WorkoutMetric.HeartRate))
        {
            // Health Services wants the heart rate's permission for an exercise without any metric too.
            if (metrics.Count == 0)
            {
                throw new WorkoutStartException(
                    WorkoutStartError.MissingPermission,
                    $"The user hasn't allowed the heart rate ({HeartRatePermission}), and this watch measures nothing else during {activityType}.");
            }

            logger.LogWarning("The workout has no heart rate, because the user hasn't allowed {Permission}.", HeartRatePermission);
        }

        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _healthServices.SetWorkoutTexts(texts.Workout, texts.WorkoutInProgress);
        _healthServices.StartExercise(
            (int)exerciseType.Value,
            metrics.Aggregate(0, (bits, metric) => bits | 1 << (int)metric),
            (float)(options.Swim?.PoolLengthMeters ?? 0),
            options.PauseAutomatically,
            [.. options.Goals.Select(goal => (int)goal.Kind)],
            [.. options.Goals.Select(goal => goal.Value)],
            [.. options.Goals.Select(goal => goal.IsRepeated)],
            options.ReplaceOtherAppsWorkout,
            this,
            new StartCallback(result));
        await result.Task;
    }

    // Google's guide has an app check both before it starts:
    // https://developer.android.com/health-and-fitness/health-services/active-data
    private void EnsureRouteAllowed()
    {
        EnsureRouteDeclared();
        if (!IsGranted(Manifest.Permission.AccessFineLocation))
        {
            throw WorkoutStartException.ForMissingLocationPermission();
        }

        var locationManager = (LocationManager)Application.Context.GetSystemService(Context.LocationService)!;
        if (!locationManager.IsProviderEnabled(LocationManager.GpsProvider))
        {
            throw WorkoutStartException.ForLocationTurnedOff();
        }
    }

    public Task<LapSummary?> MarkLapAsync()
    {
        var result = new TaskCompletionSource<LapSummary?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _healthServices.MarkLap(new LapCallback(result, logger));
        return result.Task;
    }

    public Task PauseWorkoutAsync()
    {
        return Run(_healthServices.PauseExercise);
    }

    public Task ResumeWorkoutAsync()
    {
        return Run(_healthServices.ResumeExercise);
    }

    public Task EndWorkoutAsync()
    {
        return Run(_healthServices.EndExercise);
    }

    public Task<bool> RecoverWorkoutAsync(WorkoutOptions options)
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _healthServices.SetWorkoutTexts(texts.Workout, texts.WorkoutInProgress);
        _healthServices.RecoverExercise(options.RecordRoute, this, new RecoveryCallback(result));
        return result.Task;
    }

    public void SendToPhone(byte[] data)
    {
    }

    public void Detach()
    {
        _healthServices.Detach();
    }

    public void OnHeartRate(double beatsPerMinute, long epochMilliseconds)
    {
        HeartRateReceived?.Invoke(beatsPerMinute, DateTimeOffset.FromUnixTimeMilliseconds(epochMilliseconds));
    }

    public void OnMetrics(int[] metrics, double[] values)
    {
        MetricsReceived?.Invoke(metrics.Zip(values).ToDictionary(pair => (WorkoutMetric)pair.First, pair => pair.Second));
    }

    public void OnLocations(double[] numbers)
    {
        LocationsReceived?.Invoke(RouteEncoding.Decode(numbers));
    }

    public void OnStateChanged(bool isPaused, long epochMilliseconds)
    {
        WorkoutStateChanged?.Invoke(
            isPaused ? WorkoutSessionState.Paused : WorkoutSessionState.Running,
            DateTimeOffset.FromUnixTimeMilliseconds(epochMilliseconds));
    }

    public void OnEnded(int reason, long epochMilliseconds)
    {
        WorkoutEnded?.Invoke((WorkoutEndReason)reason, DateTimeOffset.FromUnixTimeMilliseconds(epochMilliseconds));
    }

    internal static string HeartRatePermission => OperatingSystem.IsAndroidVersionAtLeast(36) ? ReadHeartRatePermission : Manifest.Permission.BodySensors;

    // Null before Android 13, where the foreground permission covers the background.
    internal static string? GetBackgroundPermission()
    {
        if (OperatingSystem.IsAndroidVersionAtLeast(36))
        {
            return ReadInBackgroundPermission;
        }

        return OperatingSystem.IsAndroidVersionAtLeast(33) ? Manifest.Permission.BodySensorsBackground : null;
    }

    private string ToAndroidPermission(HealthDataType dataType)
    {
        return dataType switch
        {
            HealthDataType.HeartRate => HeartRatePermission,
            HealthDataType.ExerciseSession or HealthDataType.ActiveCaloriesBurned or HealthDataType.Steps => Manifest.Permission.ActivityRecognition,
            _ => throw new UnreachableException($"{dataType} is in {nameof(SupportedDataTypes)} without a permission."),
        };
    }

    private IEnumerable<string> ToRequested(HealthDataType dataType)
    {
        yield return ToAndroidPermission(dataType);
        if (dataType != HealthDataType.ExerciseSession)
        {
            yield break;
        }

        // A workout runs without these two, but the user sees neither its heart rate nor its notification then.
        yield return HeartRatePermission;
        if (OperatingSystem.IsAndroidVersionAtLeast(33))
        {
            yield return Manifest.Permission.PostNotifications;
        }
    }

    internal static bool IsGranted(string permission)
    {
        return Application.Context.CheckSelfPermission(permission) == Permission.Granted;
    }

    private static HealthPermissionStatus ToStatus(bool isGranted)
    {
        return isGranted ? HealthPermissionStatus.Granted : HealthPermissionStatus.Denied;
    }

    private async Task<IReadOnlyDictionary<ExerciseType, WatchExercise>> GetExerciseTypesAsync()
    {
        var result = new TaskCompletionSource<IReadOnlyDictionary<ExerciseType, WatchExercise>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _healthServices.GetCapabilities(new CapabilitiesCallback(result));
        return await result.Task;
    }

    internal static Task Run(Action<WatchiousHealthServices.ICallback> start)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        start(new CompletionCallback(result));
        return result.Task;
    }

    private sealed class CompletionCallback(TaskCompletionSource result) : Java.Lang.Object, WatchiousHealthServices.ICallback
    {
        public void OnComplete(string? error)
        {
            if (error is null)
            {
                result.TrySetResult();
                return;
            }

            result.TrySetException(new InvalidOperationException(error));
        }
    }

    private sealed class StartCallback(TaskCompletionSource result) : Java.Lang.Object, WatchiousHealthServices.IStartCallback
    {
        public void OnStarted()
        {
            result.TrySetResult();
        }

        public void OnOtherAppsExerciseRunning()
        {
            result.TrySetException(new WorkoutStartException(
                WorkoutStartError.OtherAppsWorkoutRunning,
                "Another app's workout is running, and starting this one would end it."));
        }

        public void OnFailed(string error)
        {
            result.TrySetException(new WorkoutStartException(WorkoutStartError.Failed, error));
        }
    }

    private sealed class LapCallback(TaskCompletionSource<LapSummary?> result, ILogger logger)
        : Java.Lang.Object, WatchiousHealthServices.ILapCallback
    {
        public void OnLapEnded(
            long endEpochMilliseconds, double distance, double energyBurned, double averageHeartRate, double maxHeartRate, double minHeartRate)
        {
            result.TrySetResult(new LapSummary(
                DateTimeOffset.FromUnixTimeMilliseconds(endEpochMilliseconds),
                ToKnown(distance),
                ToKnown(energyBurned),
                ToKnown(averageHeartRate),
                ToKnown(maxHeartRate),
                ToKnown(minHeartRate)));
        }

        // Not every exercise type has laps, and Health Services doesn't tell which do.
        public void OnFailed(string error)
        {
            logger.LogDebug("Health Services has no laps in this workout: {Error}", error);
            result.TrySetResult(null);
        }

        private static double? ToKnown(double value)
        {
            return double.IsNaN(value) ? null : value;
        }
    }

    private sealed class RecoveryCallback(TaskCompletionSource<bool> result)
        : Java.Lang.Object, WatchiousHealthServices.IRecoveryCallback
    {
        public void OnRecovered(bool isRunning)
        {
            result.TrySetResult(isRunning);
        }
    }

    private sealed class CapabilitiesCallback(TaskCompletionSource<IReadOnlyDictionary<ExerciseType, WatchExercise>> result)
        : Java.Lang.Object, WatchiousHealthServices.ICapabilitiesCallback
    {
        private static readonly WorkoutMetric[] Metrics = Enum.GetValues<WorkoutMetric>();

        public void OnCapabilities(int[] exerciseTypes, int[] metrics, bool[] canPauseAutomatically)
        {
            result.TrySetResult(exerciseTypes.Zip(metrics, canPauseAutomatically).ToDictionary(
                exercise => (ExerciseType)exercise.First,
                exercise => new WatchExercise([.. Metrics.Where(metric => (exercise.Second & 1 << (int)metric) != 0)], exercise.Third)));
        }

        public void OnFailed(string error)
        {
            result.TrySetException(new InvalidOperationException(error));
        }
    }
}
