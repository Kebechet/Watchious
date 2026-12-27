using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// What Kebechet.Types.Health has no types for yet: https://github.com/Kebechet/Watchious/issues/@ISSUE@

/// <summary>Mindful minutes to save in Health, such as a breathing exercise.</summary>
public class MindfulSessionWriteData : HealthWriteRangeData;

/// <summary>Water to save in Health.</summary>
public class HydrationWriteData : HealthWriteData
{
    /// <summary>In liters.</summary>
    public required double Volume { get; init; }
}
