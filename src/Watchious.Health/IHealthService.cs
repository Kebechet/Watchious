using Kebechet.Types.Health.Enums;
using Kebechet.Types.Health.Enums.Errors;
using Kebechet.Types.Health.Models;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

/// <summary>
/// The watch's health data: permissions, live workouts and the heart rate. HealthKit on watchOS, Health Services on Wear OS.
/// </summary>
/// <remarks>Kebechet.Maui.Health's service shape and types (Kebechet.Types.Health), for what a watch does.</remarks>
public interface IHealthService
{
    /// <summary>Whether this device has the watch's health service: Health Services on Wear OS, HealthKit on watchOS.</summary>
    bool IsSupported { get; }

    /// <summary>Workouts.</summary>
    IHealthWorkoutService Activity { get; }

    /// <summary>The heart rate without a workout.</summary>
    IHeartRateService HeartRate { get; }

    /// <summary>What the user did today, such as the steps.</summary>
    IDailyTotalsService Today { get; }

    /// <summary>Asks the user to allow health data.</summary>
    /// <remarks>For HealthDataType.ExerciseSession, HeartRate, ActiveCaloriesBurned and Steps.</remarks>
    /// <param name="healthPermissions">What the app wants to read or write.</param>
    /// <param name="canRequestBackgroundReadPermission">
    /// Wear OS asks separately whether the app may read the heart rate while it isn't open and no workout runs. The project
    /// sets WatchiousHealthInBackground for it.
    /// </param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>What the user answered.</returns>
    /// <exception cref="HealthDataTypeNotSupportedException">
    /// The watch or this package doesn't offer one of the types.
    /// </exception>
    Task<RequestPermissionResult> RequestPermissions(
        IList<HealthPermissionDto> healthPermissions,
        bool canRequestBackgroundReadPermission = false,
        CancellationToken cancellationToken = default);

    /// <summary>What the user allows, without asking them.</summary>
    /// <remarks>
    /// HealthKit never tells whether the app may read, so there a read is Undisclosed; Wear OS says Denied also for what the
    /// user was never asked.
    /// </remarks>
    /// <param name="permissions">What the app wants to know about.</param>
    /// <param name="cancellationToken">Stops the question to the watch.</param>
    /// <returns>The answer for each permission.</returns>
    Task<IList<HealthPermissionStatusResult>> GetPermissionStatuses(
        IList<HealthPermissionDto> permissions,
        CancellationToken cancellationToken = default);

    /// <summary>Opens the watch's settings page for the app, where the user can allow what they refused before.</summary>
    /// <returns>Whether it opened. watchOS has none that an app can open: OpenPermissionSettingsError.NotSupported.</returns>
    Result<OpenPermissionSettingsError> OpenPermissionSettings();
}

/// <summary>Records workouts, one at a time, and tells what the watch measures during them.</summary>
public interface IHealthWorkoutService
{
    /// <summary>
    /// Asks the user for what WorkoutOptions.RecordRoute needs beyond the workout itself: the location, and on an Apple Watch
    /// also that the app may save routes in Health.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>
    /// False when the user refuses the precise location; asked again, the watch may answer without showing anything.
    /// </returns>
    /// <exception cref="InvalidOperationException">The project doesn't set WatchiousWorkoutRoutes.</exception>
    Task<bool> RequestRoutePermission(CancellationToken cancellationToken = default);

    /// <summary>Where the user has been in the running workout, for a page that opens during it.</summary>
    /// <returns>The positions, the oldest first. Empty when none runs or records its route.</returns>
    Task<IReadOnlyList<Location>> GetRoute();

    /// <summary>What the running workout has measured so far, for a page that opens during it.</summary>
    /// <returns>The values, or null when none runs.</returns>
    Task<WorkoutMetrics?> GetMetrics();

    /// <summary>Which workouts this watch can record, and what it measures during each.</summary>
    /// <returns>The answer of the watch.</returns>
    Task<WorkoutCapabilities> GetCapabilities();

    /// <summary>The running or paused workout.</summary>
    /// <returns>The workout, or null when none runs.</returns>
    Task<WorkoutSession?> GetActive();

    /// <summary>Whether a workout runs that isn't paused.</summary>
    /// <returns>True when one does.</returns>
    Task<bool> IsRunning();

    /// <summary>Whether the workout is paused.</summary>
    /// <returns>True when it is.</returns>
    Task<bool> IsPaused();

    /// <summary>Starts a workout.</summary>
    /// <param name="activityType">What the user does. A swim needs WorkoutOptions.Swim.</param>
    /// <param name="title">The workout's name, which its WorkoutDto has at the end.</param>
    /// <param name="options">How it starts. WorkoutOptions.Default without them.</param>
    /// <returns>A task that ends once the workout runs.</returns>
    /// <exception cref="WorkoutStartException">
    /// The watch refuses: an activity type it doesn't have, a missing permission, or another app's running workout
    /// (WorkoutOptions.ReplaceOtherAppsWorkout).
    /// </exception>
    Task Start(ActivityType activityType, string? title = null, WorkoutOptions? options = null);

    /// <summary>Pauses the workout.</summary>
    /// <returns>A task that completes when the watch says that the workout is paused.</returns>
    Task Pause();

    /// <summary>Goes on with a paused workout.</summary>
    /// <returns>A task that completes when the watch says that the workout runs again.</returns>
    Task Resume();

    /// <summary>Ends the workout.</summary>
    /// <returns>
    /// The finished workout, with the heart rate statistics the watch measured. Null when none runs, also when the watch ended
    /// it itself: that one comes with WorkoutEnded.
    /// </returns>
    Task<WorkoutDto?> End();

    /// <summary>A workout has ended: through End, or because the watch ended it, which can happen at any time.</summary>
    /// <remarks>
    /// One that the watch ended while nobody listened comes as soon as someone does. For an app that saves its workouts
    /// IWorkoutHandler is the better place, since it runs without a page too. Raised on any thread, as is StateChanged.
    /// </remarks>
    event EventHandler<WorkoutEndedEventArgs>? WorkoutEnded;

    /// <summary>
    /// The workout started, was paused or runs again: through this service or by the watch itself, such as when the user
    /// presses both buttons of an Apple Watch.
    /// </summary>
    event EventHandler<WorkoutSession>? StateChanged;

    /// <summary>
    /// Everything that the workout has measured so far, each time the watch measured something: about every second or few.
    /// Raised on any thread, like HeartRateReceived.
    /// </summary>
    event EventHandler<WorkoutMetrics>? MetricsReceived;

    /// <summary>Where the user is, about once a second while a workout with WorkoutOptions.RecordRoute runs.</summary>
    /// <remarks>
    /// The first one takes a while, until the watch has found its position. With the screen off a Wear OS watch sends many at
    /// once. Raised on any thread, like HeartRateReceived.
    /// </remarks>
    event EventHandler<Location>? LocationReceived;

    /// <summary>The watch's own: heart rate while a workout runs, about every second or few.</summary>
    /// <remarks>
    /// Raised on any thread: the main thread on Wear OS, a background one on watchOS. Subscribers unsubscribe when they are
    /// disposed.
    /// </remarks>
    event EventHandler<HeartRateDto>? HeartRateReceived;
}
