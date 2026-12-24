using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

public enum WorkoutStartError
{
    // The watch refused for a reason that has no value of its own here; the message is the watch's.
    Failed,
    // Another app's workout runs, which starting this one would end. Ask the user, then start with
    // WorkoutOptions.ReplaceOtherAppsWorkout.
    OtherAppsWorkoutRunning,
    // The watch has no such workout: IHealthWorkoutService.GetCapabilities tells which it has.
    ActivityTypeNotSupported,
    // The user hasn't allowed workouts: ask with IHealthService.RequestPermissions for HealthDataType.ExerciseSession.
    MissingPermission,
}

// The watch didn't start the workout.
public sealed class WorkoutStartException : Exception
{
    internal WorkoutStartException(WorkoutStartError error, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Error = error;
    }

    public WorkoutStartError Error { get; }

    internal static WorkoutStartException ForActivityType(ActivityType activityType)
    {
        return new WorkoutStartException(
            WorkoutStartError.ActivityTypeNotSupported,
            $"This watch has no {activityType} workout. {nameof(IHealthWorkoutService.GetCapabilities)} tells which it has; {nameof(ActivityType)}.{nameof(ActivityType.Unknown)} is a workout of no particular kind.");
    }
}
