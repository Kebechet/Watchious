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

    // False for a session that is no workout to the user, such as a breathing exercise that wants the live heart rate of an Apple
    // Watch (IHeartRateService): HealthKit drops it at its end, so that neither Health nor Fitness shows it. The app gets it as
    // always, with End and in its IWorkoutHandlers. Wear OS never saves an app's workout by itself.
    public bool SaveInHealth { get; init; } = true;

    // Shows the workout live in the iPhone app of an Apple Watch app, which watchOS starts for it: the iPhone gets a session that
    // it can pause and end too, and the WorkoutMetrics as JSON. The workout runs all the same while the iPhone is out of reach.
    // ⚠️ Nothing happens on Wear OS, which has no such thing. The package's README shows the iPhone's side.
    public bool MirrorToPhone { get; init; }
}

public enum WorkoutPlace
{
    Indoor,
    Outdoor,
}
