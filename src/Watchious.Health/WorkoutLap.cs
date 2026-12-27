namespace Watchious.Health;

/// <summary>A part of a workout, between two calls of IHealthWorkoutService.MarkLap: a lap, an interval or a set.</summary>
public sealed record WorkoutLap
{
    /// <summary>1 for the first one.</summary>
    public required int Number { get; init; }

    /// <summary>When the lap before it ended, or the workout started.</summary>
    public required DateTimeOffset StartTime { get; init; }

    /// <summary>When the app marked it, or the workout ended.</summary>
    public required DateTimeOffset EndTime { get; init; }

    /// <summary>How long it took, without the pauses.</summary>
    public required TimeSpan ActiveDuration { get; init; }

    /// <summary>How far the user came in it, in meters. Null when the watch doesn't measure it.</summary>
    public double? Distance { get; init; }

    /// <summary>The energy that the user burned in it, in kilocalories. Null when the watch doesn't measure it.</summary>
    public double? EnergyBurned { get; init; }

    /// <summary>In beats per minute. Null without any heart rate in it.</summary>
    public double? AverageHeartRate { get; init; }

    /// <summary>In beats per minute. Null without any heart rate in it.</summary>
    public double? MaxHeartRate { get; init; }

    /// <summary>In beats per minute. Null without any heart rate in it.</summary>
    public double? MinHeartRate { get; init; }
}

// What the watch itself measured during a lap.
internal sealed record LapSummary(
    DateTimeOffset EndTime,
    double? Distance,
    double? EnergyBurned,
    double? AverageHeartRate,
    double? MaxHeartRate,
    double? MinHeartRate);

internal readonly record struct HeartRateStats(int Count, double Sum, double? Max, double? Min)
{
    public double? Average => Count == 0 ? null : Sum / Count;

    public HeartRateStats Add(double beatsPerMinute)
    {
        return new HeartRateStats(
            Count + 1, Sum + beatsPerMinute, Math.Max(Max ?? beatsPerMinute, beatsPerMinute), Math.Min(Min ?? beatsPerMinute, beatsPerMinute));
    }
}
