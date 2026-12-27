namespace Watchious.Health;

/// <summary>How a workout starts.</summary>
public sealed record WorkoutOptions
{
    /// <summary>A workout that Health keeps, without a route or anything else.</summary>
    public static WorkoutOptions Default { get; } = new();

    /// <summary>Whether it may end another app's workout, as a watch runs one workout at a time.</summary>
    /// <remarks>
    /// On Wear OS a start refuses that with WorkoutStartError.OtherAppsWorkoutRunning unless this is true, to let the app ask
    /// the user first. ⚠️ watchOS doesn't tell whether another app's workout runs: there a start just ends it.
    /// </remarks>
    public bool ReplaceOtherAppsWorkout { get; init; }

    /// <summary>Where a swim takes place, for ActivityType.Swimming, which needs it: Swim.Pool(25) or Swim.OpenWater.</summary>
    public Swim? Swim { get; init; }

    /// <summary>
    /// Whether the workout is inside or outdoors. Null leaves it to the watch, which then measures a run or a ride as one
    /// outdoors.
    /// </summary>
    public WorkoutPlace? Place { get; init; }

    /// <summary>
    /// Records where the user goes with the watch's GPS: WorkoutEndedEventArgs.Route has the whole way, and on Wear OS the
    /// distance comes from the GPS too.
    /// </summary>
    /// <remarks>
    /// For a workout outdoors, which Place then may leave out. The project sets WatchiousWorkoutRoutes for it, and the app asks
    /// the user first with IHealthWorkoutService.RequestRoutePermission.
    /// </remarks>
    public bool RecordRoute { get; init; }

    /// <summary>What the user wants to reach: IHealthWorkoutService.GoalReached tells when.</summary>
    public IReadOnlyList<WorkoutGoal> Goals { get; init; } = [];

    /// <summary>
    /// Has the watch pause the workout when the user stops, and resume it when they go on: IHealthWorkoutService.StateChanged tells both.
    /// </summary>
    /// <remarks>
    /// ⚠️ Only on Wear OS and only for some activity types, which WorkoutCapabilities.CanPauseAutomatically tells. For any other the start
    /// fails with WorkoutStartError.AutomaticPauseNotSupported. On an Apple Watch only the user can turn it on, for runs, in the watch's
    /// settings.
    /// </remarks>
    public bool PauseAutomatically { get; init; }

    /// <summary>Whether an Apple Watch keeps the workout in Health and Fitness. True by default.</summary>
    /// <remarks>
    /// False for a session that is no workout to the user, such as a breathing exercise that wants the live heart rate of an
    /// Apple Watch (IHeartRateService): HealthKit drops it at its end, so that neither Health nor Fitness shows it. The app
    /// gets it as always, with End and in its IWorkoutHandlers. Wear OS never saves an app's workout by itself.
    /// </remarks>
    public bool SaveInHealth { get; init; } = true;

    /// <summary>
    /// Shows the workout live in the iPhone app of an Apple Watch app, which watchOS starts for it: the iPhone gets a session
    /// that it can pause and end too, and the WorkoutMetrics as JSON. The workout runs all the same while the iPhone is out of
    /// reach.
    /// </summary>
    /// <remarks>
    /// ⚠️ Nothing happens on Wear OS, which has no such thing. The package's README shows the iPhone's side.
    /// </remarks>
    public bool MirrorToPhone { get; init; }
}

/// <summary>Whether a workout is inside or outdoors.</summary>
public enum WorkoutPlace
{
    /// <summary>Inside, where the GPS finds no position.</summary>
    Indoor,

    /// <summary>Outdoors.</summary>
    Outdoor,
}
