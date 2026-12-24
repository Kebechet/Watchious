namespace Watchious.Health;

// How a workout starts.
public sealed record WorkoutOptions
{
    public static WorkoutOptions Default { get; } = new();

    // A watch runs one workout at a time, so starting one ends another app's. On Wear OS a start refuses that with
    // WorkoutStartError.OtherAppsWorkoutRunning unless this is true, to let the app ask the user first.
    // ⚠️ watchOS doesn't tell whether another app's workout runs: there a start just ends it.
    public bool ReplaceOtherAppsWorkout { get; init; }

    // For ActivityType.Swimming, which needs it: Swim.Pool(25) or Swim.OpenWater.
    public Swim? Swim { get; init; }

    // Null leaves it to the watch, which then measures a run or a ride as one outdoors.
    public WorkoutPlace? Place { get; init; }

    // Records where the user goes with the watch's GPS: WorkoutEndedEventArgs.Route has the whole way, and on Wear OS the
    // distance comes from the GPS too. For a workout outdoors, which Place then may leave out. The project sets
    // WatchiousWorkoutRoutes for it, and the app asks the user first with IHealthWorkoutService.RequestRoutePermission.
    public bool RecordRoute { get; init; }
}

public enum WorkoutPlace
{
    Indoor,
    Outdoor,
}
