using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

/// <summary>Why a workout ended.</summary>
// The numbers are what the hosts' native code sends (WatchiousHealthServices.java, HealthKitWorkout.swift) and what is kept in
// the app's data folder.
public enum WorkoutEndReason
{
    /// <summary>The app ended it, through IHealthWorkoutService.End.</summary>
    User = 0,

    /// <summary>Another app started a workout, and a watch runs only one at a time.</summary>
    OtherApp = 1,

    /// <summary>The user took a permission away that the workout needs.</summary>
    PermissionLost = 2,

    /// <summary>The watch ended it on its own, for example because it was paused for too long.</summary>
    System = 3,

    /// <summary>Something went wrong on the watch.</summary>
    Failed = 4,

    /// <summary>
    /// The app was closed or crashed, and the watch didn't keep the workout: it was over when the app started again.
    /// </summary>
    AppStopped = 5,

    /// <summary>
    /// The user ended it in the iPhone app that mirrors it (WorkoutOptions.MirrorToPhone), with HKWorkoutSession.stopActivity.
    /// </summary>
    Phone = 6,
}

/// <summary>A finished workout, and why it ended.</summary>
/// <param name="workout">
/// What the app measured until then: also when the watch ended the workout it has its times, pauses and heart rate.
/// </param>
/// <param name="reason">Why it ended.</param>
public sealed class WorkoutEndedEventArgs(WorkoutDto workout, WorkoutEndReason reason) : EventArgs
{
    /// <summary>
    /// What the app measured until then: also when the watch ended the workout it has its times, pauses and heart rate.
    /// </summary>
    public WorkoutDto Workout { get; } = workout;

    /// <summary>Why the workout ended.</summary>
    public WorkoutEndReason Reason { get; } = reason;

    /// <summary>
    /// Where the user went, about a position for each second, without the pauses. Empty without WorkoutOptions.RecordRoute, and
    /// when the GPS found no position.
    /// </summary>
    public IReadOnlyList<Location> Route { get; init; } = [];

    /// <summary>
    /// The laps that the app marked (IHealthWorkoutService.MarkLap), and as the last one the rest of the workout after them. Empty when it
    /// marked none.
    /// </summary>
    public IReadOnlyList<WorkoutLap> Laps { get; init; } = [];
}

/// <summary>What the app does with each finished workout, such as saving it, also when no page shows the workout.</summary>
/// <remarks>
/// <code>
/// builder.Services.AddWorkoutHandler&lt;WorkoutLog&gt;();
/// </code>
/// It gets the app's services through its constructor and runs without a page, on a thread pool thread. It has a few seconds.
/// </remarks>
public interface IWorkoutHandler
{
    /// <summary>A workout has ended.</summary>
    /// <remarks>
    /// If this throws, the same workout comes again at the next start of the app, so that none gets lost. For the same reason
    /// one may, rarely, come twice, with the same WorkoutDto.Id.
    /// </remarks>
    /// <param name="ended">The workout.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnWorkoutEndedAsync(WorkoutEndedEventArgs ended, CancellationToken cancellationToken);
}
