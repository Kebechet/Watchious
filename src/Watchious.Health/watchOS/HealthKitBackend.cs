using System.Collections.Concurrent;
using System.Diagnostics;
using System.Runtime.InteropServices;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Microsoft.Extensions.Logging;

namespace Watchious.Health;

// HealthKit workouts through the SwiftUI host (watchOS/HealthKitWorkout.swift, which Watchious.Sdk compiles into the
// host): HKWorkoutSession with an HKLiveWorkoutBuilder, whose heart rate statistics come back through a callback.
// Asynchronous HealthKit calls complete through another callback, matched by a token.
internal sealed partial class HealthKitBackend : IHealthBackend, IDisposable
{
    // The registered instance, which the native callbacks (static by nature) reach. The service is a singleton.
    private static HealthKitBackend? _current;

    private readonly ConcurrentDictionary<long, TaskCompletionSource<int>> _pending = new();
    private readonly ILogger _logger;
    private long _lastToken;

    public unsafe HealthKitBackend(ILogger<HealthKitBackend> logger)
    {
        _logger = logger;
        _current = this;
        SetCallbacks(&OnHeartRate, &OnMetrics, &OnCompleted, &OnWorkoutState, &OnWorkoutEnded);
    }

    public bool IsSupported => IsHealthDataAvailable() != 0;

    public string PlatformName => "watchOS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = HealthDataTypes.All;

    public HealthDataSdk DataSdk => HealthDataSdk.AppleHealthKit;

    public string? DataOrigin { get; } = BundleIdentifier();

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<IReadOnlyDictionary<WorkoutMetric, double>>? MetricsReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    // HealthKit never tells an app whether it may read, only whether the app may save workouts, which starting one needs.
    public HealthPermissionStatus GetPermissionStatus(HealthPermissionDto permission)
    {
        if (permission.PermissionType == PermissionType.Read)
        {
            return HealthPermissionStatus.Undisclosed;
        }

        // HKAuthorizationStatus
        return GetWorkoutSharingStatus() switch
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
        var read = permissions.Aggregate(HealthKitTypes.None, (types, permission) => types | ToReadTypes(permission.HealthDataType));
        var share = permissions.Any(permission => permission.HealthDataType == HealthDataType.ExerciseSession) ? HealthKitTypes.Workouts : HealthKitTypes.None;
        var isScreenShown = await RunAsync(token => RequestAuthorization(read, share, token)).WaitAsync(cancellationToken);
        return new PermissionAnswer(isScreenShown != 0);
    }

    public void EnsureBackgroundReadDeclared()
    {
    }

    // The user manages them in the watch's Settings, or in the iPhone's Health app, and no URL opens either.
    public bool OpenPermissionSettings()
    {
        return false;
    }

    public Task<WorkoutCapabilities> GetCapabilitiesAsync()
    {
        return Task.FromResult(HealthKitActivityTypes.Capabilities);
    }

    // HealthKit doesn't tell whether another app's workout runs. Starting this one ends it:
    // https://developer.apple.com/documentation/healthkit/hkerror/erroranotherworkoutsessionstarted
    public async Task StartWorkoutAsync(ActivityType activityType, WorkoutOptions options)
    {
        var type = HealthKitActivityTypes.Find(activityType);
        if (type is null)
        {
            throw WorkoutStartException.ForActivityType(activityType);
        }

        try
        {
            await RunAsync(token => StartWorkout(type.Value.RawValue, type.Value.IsIndoor ? 1 : 0, options.Swim?.PoolLengthMeters ?? 0, token));
        }
        catch (HealthKitException exception)
        {
            throw new WorkoutStartException(ToStartError(exception.Code), exception.Message, exception);
        }
    }

    // code is an HKError.Code.
    private static WorkoutStartError ToStartError(int code)
    {
        return code switch
        {
            // errorAuthorizationDenied, errorAuthorizationNotDetermined, errorRequiredAuthorizationDenied
            4 or 5 or 10 => WorkoutStartError.MissingPermission,
            // errorAnotherWorkoutSessionStarted
            8 => WorkoutStartError.OtherAppsWorkoutRunning,
            _ => WorkoutStartError.Failed,
        };
    }

    // A workout shows what it measures, so asking for workouts asks for that too.
    private static HealthKitTypes ToReadTypes(HealthDataType dataType)
    {
        return dataType switch
        {
            HealthDataType.ExerciseSession => HealthKitTypes.Workouts | HealthKitTypes.HeartRate | HealthKitTypes.ActiveEnergy,
            HealthDataType.HeartRate => HealthKitTypes.HeartRate,
            HealthDataType.ActiveCaloriesBurned => HealthKitTypes.ActiveEnergy,
            HealthDataType.Steps => HealthKitTypes.Steps,
            _ => throw new UnreachableException($"{dataType} is in {nameof(SupportedDataTypes)} without a HealthKit type."),
        };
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

    public async Task<bool> RecoverWorkoutAsync()
    {
        await RunAsync(RecoverWorkout);
        return HasWorkout() != 0;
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

    // The bits that watchious_health_request_authorization takes.
    [Flags]
    private enum HealthKitTypes
    {
        None = 0,
        HeartRate = 1,
        ActiveEnergy = 2,
        Steps = 4,
        Workouts = 8,
    }

    private sealed class HealthKitException(int code, string message) : InvalidOperationException(message)
    {
        // An HKError.Code, or -1 for an error that isn't HealthKit's.
        public int Code { get; } = code;
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_set_callbacks")]
    private static unsafe partial void SetCallbacks(
        delegate* unmanaged<double, double, void> onHeartRate,
        delegate* unmanaged<int*, double*, int, void> onMetrics,
        delegate* unmanaged<long, int, byte*, void> onCompleted,
        delegate* unmanaged<int, double, void> onWorkoutState,
        delegate* unmanaged<int, double, void> onWorkoutEnded);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_is_available")]
    private static partial int IsHealthDataAvailable();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_workout_sharing_status")]
    private static partial int GetWorkoutSharingStatus();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_request_authorization")]
    private static partial void RequestAuthorization(HealthKitTypes read, HealthKitTypes share, long token);

    // The marshaller frees the strdup'd copy: Marshal.FreeCoTaskMem is free() on Apple platforms.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_bundle_identifier", StringMarshalling = StringMarshalling.Utf8)]
    private static partial string? BundleIdentifier();

    // poolLengthMeters is 0 for anything but a swim in a pool.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_start_workout")]
    private static partial void StartWorkout(int activityType, int isIndoor, double poolLengthMeters, long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_pause_workout")]
    private static partial void PauseWorkout();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_resume_workout")]
    private static partial void ResumeWorkout();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_recover_workout")]
    private static partial void RecoverWorkout(long token);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_has_workout")]
    private static partial int HasWorkout();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_end_workout")]
    private static partial void EndWorkout(long token);
}
