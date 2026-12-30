using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Health;

// HealthKit workouts through the SwiftUI host (watchOS/HealthKitWorkout.swift, which Watchious.Sdk compiles into the
// host): HKWorkoutSession with an HKLiveWorkoutBuilder, whose statistics come back through callbacks.
// Asynchronous HealthKit calls complete through another callback, matched by a token.
internal sealed partial class HealthKitBackend : IHealthBackend, IDisposable
{
    // The registered instance, which the native callbacks (static by nature) reach. The service is a singleton.
    private static HealthKitBackend? _current;

    private readonly ConcurrentDictionary<long, TaskCompletionSource<int>> _pending = new();
    private readonly IReadOnlyCollection<ActivityType>? _activityTypes;
    private readonly IPermissions _permissions;
    private readonly ILogger _logger;
    private long _lastToken;

    public unsafe HealthKitBackend(IReadOnlyCollection<ActivityType>? activityTypes, IPermissions permissions, ILogger<HealthKitBackend> logger)
    {
        _permissions = permissions;
        _activityTypes = activityTypes;
        _logger = logger;
        _current = this;
        HeartRate = new HealthKitHeartRate(RunAsync, logger);
        Today = new HealthKitDailyTotals(RunAsync, AskToReadAsync, logger);
        AppleWorkouts = new HealthKitAppleWorkouts(logger);
        SetCallbacks(&OnHeartRate, &OnMetrics, &OnLocations, &OnCompleted, &OnWorkoutState, &OnWorkoutEnded);
    }

    public bool IsSupported => IsHealthDataAvailable() != 0;

    public bool KeepsWorkouts => IsSupported;

    public string PlatformName => "watchOS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = HealthDataTypes.WithRecords;

    public HealthDataSdk DataSdk => HealthDataSdk.AppleHealthKit;

    public string? DataOrigin { get; } = BundleIdentifier();

    public IHeartRateBackend HeartRate { get; }

    public IDailyTotalsBackend Today { get; }

    public IHealthRecordsBackend? Records { get; } = new HealthKitRecords();

    public IAppleWorkoutBackend? AppleWorkouts { get; }

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    public Action<IReadOnlyList<Location>>? LocationsReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    // HealthKit never tells an app whether it may read, only whether it may save.
    public HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission)
    {
        if (permission.PermissionType == PermissionType.Read)
        {
            return HealthPermissionStatus.Undisclosed;
        }

        var record = HealthRecordTypes.FindWritable(permission.HealthDataType);
        return record is null ? ToStatus(GetWorkoutSharingStatus()) : Records!.GetSaveStatus(record.Value);
    }

    internal static HealthPermissionStatus ToStatus(int authorizationStatus)
    {
        // HKAuthorizationStatus
        return authorizationStatus switch
        {
            0 => HealthPermissionStatus.NotDetermined,
            2 => HealthPermissionStatus.Granted,
            _ => HealthPermissionStatus.Denied,
        };
    }

    public async Task<PermissionAnswer> RequestPermissionsAsync(
        IReadOnlyList<HealthPermissionDto> permissions,
        bool canRequestBackgroundRead,
        CancellationToken cancellationToken)
    {
        var ofWorkouts = permissions.Where(permission => HealthDataTypes.All.Contains(permission.HealthDataType));
        var read = ofWorkouts.Aggregate(HealthKitTypes.None, (types, permission) => types | ToReadTypes(permission.HealthDataType));
        var share = permissions.Any(permission => permission.HealthDataType == HealthDataType.ExerciseSession) ? HealthKitTypes.Workouts : HealthKitTypes.None;
        var readRecords = HealthKitRecords.ToBits(FindRecords(permissions, PermissionType.Read, HealthRecordTypes.FindReadable));
        var shareRecords = HealthKitRecords.ToBits(FindRecords(permissions, PermissionType.Write, HealthRecordTypes.FindWritable));
        // One question for all of them.
        var isScreenShown = await RunAsync(token => RequestAuthorization(read, share, readRecords, shareRecords, token)).WaitAsync(cancellationToken);
        return new PermissionAnswer(isScreenShown != 0);
    }

    private static IEnumerable<HealthRecordType> FindRecords(
        IEnumerable<HealthPermissionDto> permissions, PermissionType access, Func<HealthDataType, HealthRecordType?> find)
    {
        return permissions
            .Where(permission => permission.PermissionType == access)
            .Select(permission => find(permission.HealthDataType))
            .OfType<HealthRecordType>();
    }

    private Task AskToReadAsync(HealthKitTypes types, CancellationToken cancellationToken)
    {
        return RunAsync(token => RequestAuthorization(types, HealthKitTypes.None, 0, 0, token)).WaitAsync(cancellationToken);
    }

    public void EnsureBackgroundReadDeclared()
    {
    }

    // The user manages them in the watch's Settings, or in the iPhone's Health app, and no URL opens either.
    public bool OpenPermissionSettings()
    {
        return false;
    }

    public async Task<bool> RequestRoutePermissionAsync(CancellationToken cancellationToken)
    {
        var access = (LocationAccess)await RunAsync(GetLocationAccess);
        if (access == LocationAccess.NotDeclared)
        {
            throw RouteNotDeclared();
        }

        var location = await _permissions.RequestAsync<Permissions.LocationWhenInUse>().WaitAsync(cancellationToken);
        if (location != PermissionStatus.Granted)
        {
            return false;
        }

        // Whether the app may also save the route in Health. A workout records one without that too.
        await RunAsync(RequestRouteAuthorization).WaitAsync(cancellationToken);
        return true;
    }

    public Task<WorkoutCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(HealthKitActivityTypes.Capabilities);
    }

    // HealthKit doesn't tell whether another app's workout runs. Starting this one ends it:
    // https://developer.apple.com/documentation/healthkit/hkerror/erroranotherworkoutsessionstarted
    public async Task StartWorkoutAsync(string workoutId, ActivityType activityType, WorkoutOptions options)
    {
        var type = HealthKitActivityTypes.Find(activityType);
        if (type is null)
        {
            throw WorkoutStartException.ForActivityType(activityType);
        }

        // Only the user can turn it on, for runs, in the watch's settings:
        // https://developer.apple.com/documentation/healthkit/hkworkouteventtype/motionpaused
        if (options.PauseAutomatically)
        {
            throw WorkoutStartException.ForAutomaticPause(activityType);
        }

        if (options.RecordRoute)
        {
            await EnsureRouteAllowedAsync(type.Value, activityType);
        }

        try
        {
            await RunAsync(token => StartWorkout(
                workoutId,
                type.Value.RawValue,
                ToPlace(type.Value, options),
                options.Swim?.PoolLengthMeters ?? 0,
                ToFeatures(options),
                token));
        }
        catch (HealthKitException exception)
        {
            var error = exception.IsPermissionMissing ? WorkoutStartError.MissingPermission : ToStartError(exception.Code);
            throw new WorkoutStartException(error, exception.Message, exception);
        }
    }

    private async Task EnsureRouteAllowedAsync(HealthKitActivityType type, ActivityType activityType)
    {
        if (type.IsIndoor)
        {
            throw WorkoutStartException.ForRoute(activityType);
        }

        var access = (LocationAccess)await RunAsync(GetLocationAccess);
        switch (access)
        {
            case LocationAccess.NotDeclared:
                throw RouteNotDeclared();
            case LocationAccess.TurnedOff:
                throw WorkoutStartException.ForLocationTurnedOff();
            case LocationAccess.NotAllowed:
                throw WorkoutStartException.ForMissingLocationPermission();
        }
    }

    // Watchious.Sdk compiles the location code into the host only for an app that declares it, and Core Location ends an app that
    // wants positions in the background without the mode for it.
    private static InvalidOperationException RouteNotDeclared()
    {
        return new InvalidOperationException(
            "To record routes, the app's project needs <WatchiousWorkoutRoutes>true</WatchiousWorkoutRoutes> and <WatchiousUsageDescription Include=\"Location\" Text=\"...\" />.");
    }

    private static WorkoutPlaceType ToPlace(HealthKitActivityType type, WorkoutOptions options)
    {
        if (type.IsIndoor || options.Place == WorkoutPlace.Indoor)
        {
            return WorkoutPlaceType.Indoor;
        }

        return options.RecordRoute || options.Place == WorkoutPlace.Outdoor ? WorkoutPlaceType.Outdoor : WorkoutPlaceType.Unknown;
    }

    // code is an HKError.Code.
    private static WorkoutStartError ToStartError(int code)
    {
        return code switch
        {
            // errorAnotherWorkoutSessionStarted
            8 => WorkoutStartError.OtherAppsWorkoutRunning,
            _ => WorkoutStartError.Failed,
        };
    }

    // A workout shows what it measures, so asking for workouts asks for that too.
    private HealthKitTypes ToReadTypes(HealthDataType dataType)
    {
        return dataType switch
        {
            HealthDataType.ExerciseSession => HealthKitTypes.Workouts | HealthKitActivityTypes.GetMeasured(_activityTypes),
            HealthDataType.HeartRate => HealthKitTypes.HeartRate,
            HealthDataType.ActiveCaloriesBurned => HealthKitTypes.ActiveEnergy,
            HealthDataType.Steps => HealthKitTypes.Steps,
            _ => throw new UnreachableException($"{dataType} is in {nameof(SupportedDataTypes)} without a HealthKit type."),
        };
    }

    public async Task<LapSummary?> MarkLapAsync()
    {
        try
        {
            await RunAsync(MarkLap);
        }
        catch (HealthKitException exception)
        {
            _logger.LogWarning(exception, "Health doesn't have the lap.");
        }

        return null;
    }

    public Task PauseWorkoutAsync()
    {
        PauseWorkout();
        return Task.CompletedTask;
    }

    public Task ResumeWorkoutAsync()
    {
        ResumeWorkout();
        return Task.CompletedTask;
    }

    public Task EndWorkoutAsync()
    {
        return RunAsync(EndWorkout);
    }

    public async Task<bool> RecoverWorkoutAsync(WorkoutOptions options)
    {
        await RunAsync(token => RecoverWorkout(ToFeatures(options), token));
        return HasWorkout() != 0;
    }

    private static WorkoutFeatures ToFeatures(WorkoutOptions options)
    {
        return (options.RecordRoute ? WorkoutFeatures.Route : WorkoutFeatures.None)
            | (options.SaveInHealth ? WorkoutFeatures.Save : WorkoutFeatures.None)
            | (options.MirrorToPhone ? WorkoutFeatures.Mirror : WorkoutFeatures.None);
    }

    public unsafe void SendToPhone(byte[] data)
    {
        fixed (byte* bytes = data)
        {
            SendToPhone(bytes, data.Length);
        }
    }

    // The session runs on in HealthKit, which keeps the app running in the background; its updates reach no one until
    // the app picks the workout up again.
    public void Detach()
    {
    }

    public void Dispose()
    {
        Interlocked.CompareExchange(ref _current, null, this);
    }

    private Task<int> RunAsync(Action<long> start)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var completion = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[token] = completion;
        start(token);
        return completion.Task;
    }

    // The native callbacks must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static void OnHeartRate(double beatsPerMinute, double unixSeconds)
    {
        try
        {
            _current?.HeartRateReceived?.Invoke(beatsPerMinute, ToTime(unixSeconds));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnMetrics(int* metrics, double* values, int count)
    {
        try
        {
            var received = new Dictionary<WorkoutMetric, double>(count);
            for (var i = 0; i < count; i++)
            {
                received[(WorkoutMetric)metrics[i]] = values[i];
            }

            _current?.MetricsReceived?.Invoke(received);
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnLocations(double* numbers, int count)
    {
        try
        {
            _current?.LocationsReceived?.Invoke(RouteEncoding.Decode(new ReadOnlySpan<double>(numbers, count)));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static void OnWorkoutState(int isPaused, double unixSeconds)
    {
        try
        {
            var state = isPaused != 0 ? WorkoutSessionState.Paused : WorkoutSessionState.Running;
            _current?.WorkoutStateChanged?.Invoke(state, ToTime(unixSeconds));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static void OnWorkoutEnded(int reason, double unixSeconds)
    {
        try
        {
            _current?.WorkoutEnded?.Invoke((WorkoutEndReason)reason, ToTime(unixSeconds));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    [UnmanagedCallersOnly]
    private static unsafe void OnCompleted(long token, int result, byte* error)
    {
        try
        {
            var current = _current;
            if (current is null || !current._pending.TryRemove(token, out var completion))
            {
                return;
            }

            if (error is null)
            {
                completion.TrySetResult(result);
                return;
            }

            completion.TrySetException(new HealthKitException(result, Marshal.PtrToStringUTF8((nint)error) ?? ""));
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "A HealthKit callback threw.");
        }
    }

    private static DateTimeOffset ToTime(double unixSeconds)
    {
        return DateTimeOffset.FromUnixTimeMilliseconds((long)(unixSeconds * 1000));
    }

    // As WorkoutRoute.swift numbers them.
    private enum LocationAccess
    {
        Allowed = 0,
        NotDeclared = 1,
        TurnedOff = 2,
        NotAllowed = 3,
    }

    // As HealthKitWorkout.swift numbers them.
    [Flags]
    private enum WorkoutFeatures
    {
        None = 0,
        Route = 1,
        Save = 2,
        Mirror = 4,
    }

    // HKWorkoutSessionLocationType
    private enum WorkoutPlaceType
    {
        Unknown = 1,
        Indoor = 2,
        Outdoor = 3,
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_set_callbacks")]
    private static unsafe partial void SetCallbacks(
        delegate* unmanaged<double, double, void> onHeartRate,
        delegate* unmanaged<int*, double*, int, void> onMetrics,
        delegate* unmanaged<double*, int, void> onLocations,
        delegate* unmanaged<long, int, byte*, void> onCompleted,
        delegate* unmanaged<int, double, void> onWorkoutState,
        delegate* unmanaged<int, double, void> onWorkoutEnded);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_is_available")]
    private static partial int IsHealthDataAvailable();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_workout_sharing_status")]
    private static partial int GetWorkoutSharingStatus();

    // The records are 1 << a HealthRecordType.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_request_authorization")]
    private static partial void RequestAuthorization(HealthKitTypes read, HealthKitTypes share, int readRecords, int shareRecords, long token);

    // The marshaller frees the strdup'd copy: Marshal.FreeCoTaskMem is free() on Apple platforms.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_bundle_identifier", StringMarshalling = StringMarshalling.Utf8)]
    private static partial string? BundleIdentifier();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_request_route_authorization")]
    private static partial void RequestRouteAuthorization(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_get_location_access")]
    private static partial void GetLocationAccess(long token);

    // poolLengthMeters is 0 for anything but a swim in a pool.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_start_workout", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void StartWorkout(
        string workoutId, int activityType, WorkoutPlaceType place, double poolLengthMeters, WorkoutFeatures features, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_mark_lap")]
    private static partial void MarkLap(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_pause_workout")]
    private static partial void PauseWorkout();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_resume_workout")]
    private static partial void ResumeWorkout();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_recover_workout")]
    private static partial void RecoverWorkout(WorkoutFeatures features, long token);

    // Copies the bytes.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_send_to_phone")]
    private static unsafe partial void SendToPhone(byte* bytes, int count);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_has_workout")]
    private static partial int HasWorkout();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_end_workout")]
    private static partial void EndWorkout(long token);
}

internal sealed class HealthKitException(int code, string message) : InvalidOperationException(message)
{
    // An HKError.Code, or -1 for an error that isn't HealthKit's.
    public int Code { get; } = code;

    // errorAuthorizationDenied, errorAuthorizationNotDetermined, errorRequiredAuthorizationDenied
    public bool IsPermissionMissing => Code is 4 or 5 or 10;
}
