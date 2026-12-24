using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

// Kebechet.Maui.Health's service shape and types (Kebechet.Types.Health), for what a watch does: permissions and live
// workouts. HealthKit on watchOS, Health Services on Wear OS.
public interface IHealthService
{
    // Whether this device has the watch's health service: Health Services on Wear OS, HealthKit on watchOS.
    bool IsSupported { get; }

    IHealthWorkoutService Activity { get; }

    // The heart rate without a workout.
    IHeartRateService HeartRate { get; }

    // For HealthDataType.ExerciseSession, HeartRate, ActiveCaloriesBurned and Steps; any other type throws
    // HealthDataTypeNotSupportedException. canRequestBackgroundReadPermission: Wear OS asks separately whether the app may read
    // the heart rate while it isn't open and no workout runs. The project sets WatchiousHealthInBackground for it.
    Task<RequestPermissionResult> RequestPermissions(
        IList<HealthPermissionDto> healthPermissions,
        bool canRequestBackgroundReadPermission = false,
        CancellationToken cancellationToken = default);

    // Without asking the user. HealthKit never tells whether the app may read, so there a read is Undisclosed; Wear OS says
    // Denied also for what the user was never asked.
    Task<IList<HealthPermissionStatusResult>> GetPermissionStatuses(
        IList<HealthPermissionDto> permissions,
        CancellationToken cancellationToken = default);

    // The watch's settings page for the app, where the user can allow what they refused before. watchOS has none that an app
    // can open: OpenPermissionSettingsError.NotSupported.
    Result<OpenPermissionSettingsError> OpenPermissionSettings();
}

public interface IHealthWorkoutService
{
    // Asks the user for what WorkoutOptions.RecordRoute needs beyond the workout itself: the location, and on an Apple Watch also
    // that the app may save routes in Health. False when the user refuses the precise location; asked again, the watch may
    // answer without showing anything. Throws InvalidOperationException when the project doesn't set WatchiousWorkoutRoutes.
    Task<bool> RequestRoutePermission(CancellationToken cancellationToken = default);

    // Where the user has been in the running workout, for a page that opens during it. Empty when none runs or records its route.
    Task<IReadOnlyList<Location>> GetRoute();

    // What the running workout has measured so far, for a page that opens during it. Null when none runs.
    Task<WorkoutMetrics?> GetMetrics();

    // Which workouts this watch can record, and what it measures during each.
    Task<WorkoutCapabilities> GetCapabilities();

    Task<WorkoutSession?> GetActive();

    Task<bool> IsRunning();

    Task<bool> IsPaused();

    // Throws WorkoutStartException when the watch refuses: an activity type it doesn't have, a missing permission, or another
    // app's running workout (WorkoutOptions.ReplaceOtherAppsWorkout). A swim needs WorkoutOptions.Swim.
    Task Start(ActivityType activityType, string? title = null, WorkoutOptions? options = null);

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

    // Everything that the workout has measured so far, each time the watch measured something: about every second or few. Raised
    // on any thread, like HeartRateReceived.
    event EventHandler<WorkoutMetrics>? MetricsReceived;

    // Where the user is, about once a second while a workout with WorkoutOptions.RecordRoute runs. The first one takes a while,
    // until the watch has found its position. With the screen off a Wear OS watch sends many at once. Raised on any thread, like
    // HeartRateReceived.
    event EventHandler<Location>? LocationReceived;

    // The watch's own: heart rate while a workout runs, about every second or few. Raised on any thread: the main
    // thread on Wear OS, a background one on watchOS. Subscribers unsubscribe when they are disposed.
    event EventHandler<HeartRateDto>? HeartRateReceived;
}
