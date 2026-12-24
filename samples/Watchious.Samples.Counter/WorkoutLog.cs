using System.Globalization;
using Watchious.Essentials;
using Watchious.Health;

namespace Watchious.Samples.Counter;

// Keeps the last workout for the workout page, also one that the watch ended while the app was in the background or closed.
public sealed class WorkoutLog(IPreferences preferences) : IWorkoutHandler
{
    private const string Key = "last_workout";

    public static string GetLast(IPreferences preferences)
    {
        return preferences.Get(Key, "")!;
    }

    public Task OnWorkoutEndedAsync(WorkoutEndedEventArgs ended, CancellationToken cancellationToken)
    {
        var workout = ended.Workout;
        var duration = TimeSpan.FromSeconds(workout.DurationSeconds);
        var heartRate = workout.AverageHeartRate is null
            ? ""
            : string.Create(CultureInfo.InvariantCulture, $", {workout.AverageHeartRate.Value:F0} bpm");
        var energy = workout.EnergyBurned is null
            ? ""
            : string.Create(CultureInfo.InvariantCulture, $", {workout.EnergyBurned.Value:F1} kcal");
        var distance = workout.Distance is null
            ? ""
            : string.Create(CultureInfo.InvariantCulture, $", {workout.Distance.Value:F0} m");
        var route = ended.Route.Count == 0 ? "" : $", {ended.Route.Count} positions";
        preferences.Set(Key, $"{workout.ActivityType}, {duration:mm\\:ss}{heartRate}{energy}{distance}{route}, {ended.Reason}");
        return Task.CompletedTask;
    }
}
