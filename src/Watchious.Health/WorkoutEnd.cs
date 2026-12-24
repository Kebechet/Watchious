using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;

namespace Watchious.Health;

// Why a workout ended. The numbers are what the hosts' native code sends (WatchiousHealthServices.java, HealthKitWorkout.swift)
// and what is kept in the app's data folder.
public enum WorkoutEndReason
{
    // Through IHealthWorkoutService.End.
    User = 0,
    // Another app started a workout, and a watch runs only one at a time.
    OtherApp = 1,
    // The user took a permission away that the workout needs.
    PermissionLost = 2,
    // The watch ended it on its own, for example because it was paused for too long.
    System = 3,
    Failed = 4,
    // The app was closed or crashed, and the watch didn't keep the workout: it was over when the app started again.
    AppStopped = 5,
    // The user ended it in the iPhone app that mirrors it (WorkoutOptions.MirrorToPhone), with HKWorkoutSession.stopActivity.
    Phone = 6,
}

// Workout is what the app measured until then: also when the watch ended the workout it has its times, pauses and heart rate.
public sealed class WorkoutEndedEventArgs(WorkoutDto workout, WorkoutEndReason reason) : EventArgs
{
    public WorkoutDto Workout { get; } = workout;

    public WorkoutEndReason Reason { get; } = reason;

    // Where the user went, about a position for each second, without the pauses. Empty without WorkoutOptions.RecordRoute, and
    // when the GPS found no position.
    public IReadOnlyList<Location> Route { get; init; } = [];
}

// What the app does with each finished workout, such as saving it, also when no page shows the workout:
//     builder.Services.AddWorkoutHandler<WorkoutLog>();
// It gets the app's services through its constructor and runs without a page, on a thread pool thread. It has a few seconds.
public interface IWorkoutHandler
{
    // If this throws, the same workout comes again at the next start of the app, so that none gets lost. For the same reason one
    // may, rarely, come twice, with the same WorkoutDto.Id.
    Task OnWorkoutEndedAsync(WorkoutEndedEventArgs ended, CancellationToken cancellationToken);
}
