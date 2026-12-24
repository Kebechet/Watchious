using System.Collections.Concurrent;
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

    // HKObjectType.workoutType()'s identifier.
    private const string WorkoutTypeIdentifier = "HKWorkoutTypeIdentifier";

    // HKError.Code.errorAnotherWorkoutSessionStarted
    private const int AnotherWorkoutSessionStarted = 8;

    private readonly ConcurrentDictionary<long, TaskCompletionSource> _pending = new();
    private readonly ILogger _logger;
    private long _lastToken;

    public unsafe HealthKitBackend(ILogger<HealthKitBackend> logger)
    {
        _logger = logger;
        _current = this;
        SetCallbacks(&OnHeartRate, &OnCompleted, &OnWorkoutState, &OnWorkoutEnded);
    }

    public bool IsSupported => IsHealthDataAvailable() != 0;

    public string PlatformName => "watchOS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = [HealthDataType.HeartRate, HealthDataType.ExerciseSession];

    public HealthDataSdk DataSdk => HealthDataSdk.AppleHealthKit;

    public string? DataOrigin { get; } = BundleIdentifier();

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    // HealthKit never tells an app whether it may read: an app learns only that the user answered. It does tell
    // whether the app may save workouts, which starting one needs, so that is the permission reported denied.
    // ExerciseSession always asks to save workouts, whatever its PermissionType, because a workout session needs it.
    public async Task<IList<string>> RequestPermissionsAsync(IList<HealthPermissionDto> permissions, CancellationToken cancellationToken)
    {
        var readHeartRate = permissions.Any(permission => permission.HealthDataType is HealthDataType.HeartRate or HealthDataType.ExerciseSession);
        var writeWorkouts = permissions.Any(permission => permission.HealthDataType == HealthDataType.ExerciseSession);
        await RunAsync(token => RequestAuthorization(readHeartRate ? 1 : 0, writeWorkouts ? 1 : 0, token)).WaitAsync(cancellationToken);
        var isWorkoutSharingAuthorized = IsWorkoutSharingAuthorized() != 0;
        return writeWorkouts && !isWorkoutSharingAuthorized ? [WorkoutTypeIdentifier] : [];
    }

    // HealthKit doesn't tell whether another app's workout runs. Starting this one ends it:
    // https://developer.apple.com/documentation/healthkit/hkerror/erroranotherworkoutsessionstarted
    public async Task StartWorkoutAsync(ActivityType activityType, bool replaceOtherAppsWorkout)
    {
        try
        {
            await RunAsync(token => StartWorkout(activityType.ToString(), token));
        }
        catch (HealthKitException exception)
        {
            var error = exception.Code == AnotherWorkoutSessionStarted ? WorkoutStartError.OtherAppsWorkoutRunning : WorkoutStartError.Failed;
            throw new WorkoutStartException(error, exception.Message, exception);
        }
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

    private Task RunAsync(Action<long> start)
    {
        var token = Interlocked.Increment(ref _lastToken);
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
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
    private static unsafe void OnCompleted(long token, int errorCode, byte* error)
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
                completion.TrySetResult();
                return;
            }

            completion.TrySetException(new HealthKitException(errorCode, Marshal.PtrToStringUTF8((nint)error) ?? ""));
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

    private sealed class HealthKitException(int code, string message) : InvalidOperationException(message)
    {
        // An HKError.Code, or -1 for an error that isn't HealthKit's.
        public int Code { get; } = code;
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_health_set_callbacks")]
    private static unsafe partial void SetCallbacks(
        delegate* unmanaged<double, double, void> onHeartRate,
        delegate* unmanaged<long, int, byte*, void> onCompleted,
        delegate* unmanaged<int, double, void> onWorkoutState,
        delegate* unmanaged<int, double, void> onWorkoutEnded);

    [LibraryImport("__Internal", EntryPoint = "watchious_health_is_available")]
    private static partial int IsHealthDataAvailable();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_workout_sharing_authorized")]
    private static partial int IsWorkoutSharingAuthorized();

    [LibraryImport("__Internal", EntryPoint = "watchious_health_request_authorization")]
    private static partial void RequestAuthorization(int readHeartRate, int writeWorkouts, long token);

    // The marshaller frees the strdup'd copy: Marshal.FreeCoTaskMem is free() on Apple platforms.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_bundle_identifier", StringMarshalling = StringMarshalling.Utf8)]
    private static partial string? BundleIdentifier();

    // activityType is Kebechet.Types.Health.Enums.ActivityType's name.
    [LibraryImport("__Internal", EntryPoint = "watchious_health_start_workout", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void StartWorkout(string activityType, long token);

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
