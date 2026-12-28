using Watchious.Essentials;

namespace Watchious.Health;

/// <summary>
/// Plans for an Apple Watch's own Workout app, which runs them with its metrics, alerts and route, so the app has no workout of its own.
/// Injected; Services.AddWatchiousHealth adds it.
/// </summary>
/// <remarks>
/// <code>
/// await Plans.OpenInWorkoutApp(plan);
/// await Plans.Schedule(plan, DateTime.Today.AddDays(1).AddHours(7));
/// </code>
/// ⚠️ Only an Apple Watch has it. On Wear OS and in the preview IsSupported is false, and every call throws FeatureNotSupportedException.
/// </remarks>
public interface IAppleWorkoutPlanService
{
    /// <summary>Whether the watch has the Workout app.</summary>
    bool IsSupported { get; }

    /// <summary>How many plans the watch keeps for the app at the same time. 0 without the Workout app.</summary>
    int MaximumScheduled { get; }

    /// <summary>Opens the Workout app with the plan, where the user starts it. The app goes off the screen.</summary>
    /// <param name="plan">The plan.</param>
    /// <returns>A task that completes when the Workout app has the plan.</returns>
    /// <exception cref="ArgumentException">The plan has a step or a value that makes no sense, such as a repeated goal.</exception>
    /// <exception cref="NotSupportedException">The Workout app doesn't take the activity, a goal or an alert.</exception>
    /// <exception cref="InvalidOperationException">The watch refuses, for example because the user has removed the Workout app.</exception>
    Task OpenInWorkoutApp(WorkoutPlan plan);

    /// <summary>Asks the user whether the app may schedule plans. The watch asks only the first time.</summary>
    /// <returns>The user's answer.</returns>
    Task<PermissionStatus> RequestPermission();

    /// <summary>Puts the plan into the Workout app for a day, with the name of the app. Asks for the permission, if the app hasn't yet.</summary>
    /// <param name="plan">The plan.</param>
    /// <param name="date">When, in the watch's time. The seconds don't count.</param>
    /// <returns>The plan with its date, for Remove and MarkComplete.</returns>
    /// <exception cref="PermissionException">The user hasn't allowed it.</exception>
    /// <exception cref="ArgumentException">The plan has a step or a value that makes no sense, such as a repeated goal.</exception>
    /// <exception cref="NotSupportedException">The Workout app doesn't take the activity, a goal or an alert.</exception>
    /// <exception cref="InvalidOperationException">
    /// The watch has MaximumScheduled plans of the app already, or drops the plan, as it does with a custom plan without blocks.
    /// </exception>
    Task<ScheduledWorkoutPlan> Schedule(WorkoutPlan plan, DateTime date);

    /// <summary>The app's plans in the Workout app, also those done.</summary>
    /// <returns>The plans by their date.</returns>
    Task<IReadOnlyList<ScheduledWorkoutPlan>> GetScheduled();

    /// <summary>Takes a plan out of the Workout app. Does nothing when it isn't there.</summary>
    /// <param name="scheduled">What Schedule or GetScheduled returned.</param>
    /// <returns>A task that completes when it is gone.</returns>
    Task Remove(ScheduledWorkoutPlan scheduled);

    /// <summary>Marks a plan as done, when the user did it outside the Workout app. Does nothing when it isn't there.</summary>
    /// <param name="scheduled">What Schedule or GetScheduled returned.</param>
    /// <returns>A task that completes when it is marked.</returns>
    Task MarkComplete(ScheduledWorkoutPlan scheduled);
}
