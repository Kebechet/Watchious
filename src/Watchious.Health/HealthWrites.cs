using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// What Kebechet.Types.Health has no types for yet: https://github.com/Kebechet/Watchious/issues/394

/// <summary>Mindful minutes to save in Health, such as a breathing exercise.</summary>
public class MindfulSessionWriteData : HealthWriteRangeData;

/// <summary>Water to save in Health.</summary>
public class HydrationWriteData : HealthWriteData
{
    /// <summary>In liters.</summary>
    public required double Volume { get; init; }
}

/// <summary>How hard the user found a workout that the app has recorded, for Health and Fitness.</summary>
/// <remarks>The Fitness app shows it as the workout's effort. Another one for the same workout replaces it.</remarks>
public class WorkoutEffortWriteData : IHealthWritable
{
    /// <summary>The Id of the workout's WorkoutDto, which has ended.</summary>
    public required string WorkoutId { get; init; }

    /// <summary>From 1 for easy to 10 for all out.</summary>
    public required int Score { get; init; }
}
