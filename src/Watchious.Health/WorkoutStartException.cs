namespace Watchious.Health;

public enum WorkoutStartError
{
    // The watch refused for a reason that has no value of its own here; the message is the watch's.
    Failed,
    // Another app's workout runs, which starting this one would end. Ask the user, then start with
    // WorkoutOptions.ReplaceOtherAppsWorkout.
    OtherAppsWorkoutRunning,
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
}
