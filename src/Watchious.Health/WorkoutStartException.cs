using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

/// <summary>Why the watch didn't start a workout.</summary>
public enum WorkoutStartError
{
    /// <summary>The watch refused for a reason that has no value of its own here; the message is the watch's.</summary>
    Failed,

    /// <summary>
    /// Another app's workout runs, which starting this one would end. Ask the user, then start with
    /// WorkoutOptions.ReplaceOtherAppsWorkout.
    /// </summary>
    OtherAppsWorkoutRunning,

    /// <summary>The watch has no such workout: IHealthWorkoutService.GetCapabilities tells which it has.</summary>
    ActivityTypeNotSupported,

    /// <summary>
    /// The user hasn't allowed workouts: ask with IHealthService.RequestPermissions for HealthDataType.ExerciseSession.
    /// </summary>
    MissingPermission,

    /// <summary>
    /// The user hasn't allowed the precise location, for which IHealthWorkoutService.RequestRoutePermission asks.
    /// </summary>
    /// <remarks>For WorkoutOptions.RecordRoute, as are the next two: start without it, or let the user change it.</remarks>
    MissingLocationPermission,

    /// <summary>The user turned location off in the watch's settings, for all apps.</summary>
    LocationTurnedOff,

    /// <summary>
    /// The watch has no positions for this activity type: WorkoutCapabilities.GetMetrics has no WorkoutMetric.Route.
    /// </summary>
    RouteNotSupported,

    /// <summary>
    /// The watch can't pause this activity type by itself (WorkoutOptions.PauseAutomatically), an Apple Watch none:
    /// WorkoutCapabilities.CanPauseAutomatically tells.
    /// </summary>
    AutomaticPauseNotSupported,
}

/// <summary>The watch didn't start the workout.</summary>
public sealed class WorkoutStartException : Exception
{
    internal WorkoutStartException(WorkoutStartError error, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    /// <summary>Why the watch didn't start it.</summary>
    public WorkoutStartError Error { get; }

    internal static WorkoutStartException ForMissingLocationPermission()
    {
        return new WorkoutStartException(
            WorkoutStartError.MissingLocationPermission,
            $"The user hasn't allowed the precise location, which a route needs. Ask with {nameof(IHealthWorkoutService)}.{nameof(IHealthWorkoutService.RequestRoutePermission)}, or start without {nameof(WorkoutOptions.RecordRoute)}.");
    }

    internal static WorkoutStartException ForLocationTurnedOff()
    {
        return new WorkoutStartException(
            WorkoutStartError.LocationTurnedOff,
            $"Location is turned off in the watch's settings. Ask the user to turn it on, or start without {nameof(WorkoutOptions.RecordRoute)}.");
    }

    internal static WorkoutStartException ForRoute(ActivityType activityType)
    {
        return new WorkoutStartException(
            WorkoutStartError.RouteNotSupported,
            $"This watch has no positions for {activityType}. Start without {nameof(WorkoutOptions.RecordRoute)}; {nameof(IHealthWorkoutService.GetCapabilities)} tells for which types it has {nameof(WorkoutMetric)}.{nameof(WorkoutMetric.Route)}.");
    }

    internal static WorkoutStartException ForAutomaticPause(ActivityType activityType)
    {
        return new WorkoutStartException(
            WorkoutStartError.AutomaticPauseNotSupported,
            $"This watch can't pause {activityType} by itself. Start without {nameof(WorkoutOptions.PauseAutomatically)}; {nameof(WorkoutCapabilities)}.{nameof(WorkoutCapabilities.CanPauseAutomatically)} tells for which types it can.");
    }

    internal static WorkoutStartException ForActivityType(ActivityType activityType)
    {
        return new WorkoutStartException(
            WorkoutStartError.ActivityTypeNotSupported,
            $"This watch has no {activityType} workout. {nameof(IHealthWorkoutService.GetCapabilities)} tells which it has; {nameof(ActivityType)}.{nameof(ActivityType.Unknown)} is a workout of no particular kind.");
    }
}
