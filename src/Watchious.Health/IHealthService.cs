using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// Kebechet.Maui.Health's service shape and types (Kebechet.Types.Health), for what a watch does: permissions and live
// workouts. HealthKit on watchOS, Health Services on Wear OS.
public interface IHealthService
{
    bool IsSupported { get; }

    IHealthWorkoutService Activity { get; }

    // For HealthDataType.HeartRate and ExerciseSession; any other type throws HealthDataTypeNotSupportedException.
    Task<RequestPermissionResult> RequestPermissions(
        IList<HealthPermissionDto> healthPermissions,
        CancellationToken cancellationToken = default);
}

public interface IHealthWorkoutService
{
    Task<WorkoutSession?> GetActive();

    Task<bool> IsRunning();

    Task<bool> IsPaused();

    // Throws WorkoutStartException when the watch refuses. A watch runs one workout at a time, so starting one ends another
    // app's: on Wear OS that is refused with WorkoutStartError.OtherAppsWorkoutRunning unless replaceOtherAppsWorkout is true,
    // to let the app ask the user first. ⚠️ watchOS doesn't tell whether another app's workout runs: there a start just ends it.
    Task Start(ActivityType activityType, string? title = null, bool replaceOtherAppsWorkout = false);

    // Both complete when the watch says that the workout is paused or runs again.
    Task Pause();

    Task Resume();

    // The finished workout, with the heart rate statistics the watch measured. Null when none runs, also when the watch ended it
    // itself: that one comes with WorkoutEnded.
    Task<WorkoutDto?> End();

    // Every workout that ended: through End, or because the watch ended it, which can happen at any time. One that the watch
    // ended while nobody listened comes as soon as someone does. For an app that saves its workouts IWorkoutHandler is the
    // better place, since it runs without a page too. Raised on any thread, as is StateChanged.
    event EventHandler<WorkoutEndedEventArgs>? WorkoutEnded;

    // The workout started, was paused or runs again: through this service or by the watch itself, such as when the user presses
    // both buttons of an Apple Watch.
    event EventHandler<WorkoutSession>? StateChanged;

    // The watch's own: heart rate while a workout runs, about every second or few. Raised on any thread: the main
    // thread on Wear OS, a background one on watchOS. Subscribers unsubscribe when they are disposed.
    event EventHandler<HeartRateDto>? HeartRateReceived;
}
