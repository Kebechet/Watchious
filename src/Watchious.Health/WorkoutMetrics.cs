namespace Watchious.Health;

/// <summary>
/// What the watch has measured of the running workout so far, named and measured as in the WorkoutDto that it ends with.
/// </summary>
/// <remarks>
/// A value is null until the watch gives it, and stays null when the watch doesn't measure it (WorkoutCapabilities.GetMetrics)
/// or the user hasn't allowed it.
/// </remarks>
public sealed record WorkoutMetrics
{
    /// <summary>The last heart rate, in beats per minute.</summary>
    public double? HeartRate { get; init; }

    /// <summary>The energy that the user burned, in kilocalories.</summary>
    /// <remarks>
    /// ⚠️ An Apple Watch counts the active energy, as its Workout app shows it; Wear OS's Health Services include the basal
    /// rate, which the user burns without any activity too.
    /// </remarks>
    public double? EnergyBurned { get; init; }

    /// <summary>How far the user has come, in meters.</summary>
    public double? Distance { get; init; }

    /// <summary>
    /// The current speed in meters per second: 0 when the user stands still, null while the workout is paused.
    /// </summary>
    public double? Speed { get; init; }

    /// <summary>The current speed as the time for a kilometer. Null when the user stands still.</summary>
    public TimeSpan? PacePerKilometer => Speed > 0 ? TimeSpan.FromSeconds(1000 / Speed.Value) : null;
}
