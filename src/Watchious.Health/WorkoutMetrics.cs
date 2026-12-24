namespace Watchious.Health;

// What the watch has measured of the running workout so far, named and measured as in the WorkoutDto that it ends with. A value
// is null until the watch gives it, and stays null when the watch doesn't measure it (WorkoutCapabilities.GetMetrics) or the
// user hasn't allowed it.
public sealed record WorkoutMetrics
{
    // The last one, in beats per minute.
    public double? HeartRate { get; init; }

    // In kilocalories. ⚠️ An Apple Watch counts the active energy, as its Workout app shows it; Wear OS's Health Services
    // include the basal rate, which the user burns without any activity too.
    public double? EnergyBurned { get; init; }

    // In meters.
    public double? Distance { get; init; }

    // The current one, in meters per second: 0 when the user stands still, null while the workout is paused.
    public double? Speed { get; init; }

    // The current speed as the time for a kilometer. Null when the user stands still.
    public TimeSpan? PacePerKilometer => Speed > 0 ? TimeSpan.FromSeconds(1000 / Speed.Value) : null;
}
