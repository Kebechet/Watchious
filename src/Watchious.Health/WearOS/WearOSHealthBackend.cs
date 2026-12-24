using System.Diagnostics;
using Android;
using Android.App;
using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Watchious.Health.Native;

namespace Watchious.Health.WearOS;

// Wear OS Health Services through the module's Java API (platforms/WearOS/health).
internal sealed class WearOSHealthBackend(string? workoutRoute) : Java.Lang.Object, IHealthBackend, WatchiousHealthServices.IListener
{
    // Android 16 replaced BODY_SENSORS with this health permission.
    private const string ReadHeartRatePermission = "android.permission.health.READ_HEART_RATE";

    private readonly WatchiousHealthServices _healthServices = new(Application.Context, workoutRoute);

    public bool IsSupported => true;

    public string PlatformName => "Wear OS";

    public IReadOnlyCollection<HealthDataType> SupportedDataTypes { get; } = [HealthDataType.HeartRate, HealthDataType.ExerciseSession];

    public HealthDataSdk DataSdk => HealthDataSdk.GoogleHealthServices;

    public string? DataOrigin => Application.Context.PackageName;

    public Action<double, DateTimeOffset>? HeartRateReceived { get; set; }

    public Action<WorkoutSessionState, DateTimeOffset>? WorkoutStateChanged { get; set; }

    public Action<WorkoutEndReason, DateTimeOffset>? WorkoutEnded { get; set; }

    public Task<IList<string>> RequestPermissionsAsync(IList<HealthPermissionDto> permissions, CancellationToken cancellationToken)
    {
        var androidPermissions = permissions.SelectMany(ToAndroidPermissions).Distinct().ToArray();
        var result = new TaskCompletionSource<IList<string>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var cancellation = cancellationToken.Register(() => result.TrySetCanceled(cancellationToken));
        _ = result.Task.ContinueWith(_ => cancellation.Dispose(), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        WatchiousPermissionActivity.Request(Application.Context, androidPermissions, new PermissionCallback(result));
        return result.Task;
    }

    public Task StartWorkoutAsync(ActivityType activityType, WorkoutOptions options)
    {
        var result = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _healthServices.StartExercise(activityType.ToString(), options.ReplaceOtherAppsWorkout, this, new StartCallback(result));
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

    public Task<bool> RecoverWorkoutAsync()
    {
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _healthServices.RecoverExercise(this, new RecoveryCallback(result));
        return result.Task;
    }

    public void Detach()
    {
        _healthServices.Detach();
    }

    public void OnHeartRate(double beatsPerMinute, long epochMilliseconds)
    {
        HeartRateReceived?.Invoke(beatsPerMinute, DateTimeOffset.FromUnixTimeMilliseconds(epochMilliseconds));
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

    private static IEnumerable<string> ToAndroidPermissions(HealthPermissionDto permission)
    {
        var heartRate = OperatingSystem.IsAndroidVersionAtLeast(36) ? ReadHeartRatePermission : Manifest.Permission.BodySensors;
        return permission.HealthDataType switch
        {
            HealthDataType.HeartRate => [heartRate],
            // A running workout shows an ongoing notification, which needs this permission from Android 13. The workout
            // runs without it too, so PermissionCallback doesn't count it as denied.
            HealthDataType.ExerciseSession when OperatingSystem.IsAndroidVersionAtLeast(33) =>
                [Manifest.Permission.ActivityRecognition, heartRate, Manifest.Permission.PostNotifications],
            HealthDataType.ExerciseSession => [Manifest.Permission.ActivityRecognition, heartRate],
            _ => throw new UnreachableException($"{permission.HealthDataType} is in {nameof(SupportedDataTypes)} without a permission."),
        };
    }

    private static Task Run(Action<WatchiousHealthServices.ICallback> start)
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

    private sealed class RecoveryCallback(TaskCompletionSource<bool> result)
        : Java.Lang.Object, WatchiousHealthServices.IRecoveryCallback
    {
        public void OnRecovered(bool isRunning)
        {
            result.TrySetResult(isRunning);
        }
    }

    private sealed class PermissionCallback(TaskCompletionSource<IList<string>> result)
        : Java.Lang.Object, WatchiousPermissionActivity.ICallback
    {
        public void OnResult(string[] deniedPermissions)
        {
            result.TrySetResult([.. deniedPermissions.Where(permission => permission != Manifest.Permission.PostNotifications)]);
        }
    }
}
