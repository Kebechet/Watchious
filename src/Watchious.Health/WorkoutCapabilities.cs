using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

/// <summary>What the watch measures while a workout runs.</summary>
public enum WorkoutMetric
{
    /// <summary>The heart rate.</summary>
    HeartRate = 0,

    /// <summary>The energy that the user burns.</summary>
    EnergyBurned = 1,

    /// <summary>How far the user has come.</summary>
    Distance = 2,

    /// <summary>How fast the user is.</summary>
    Speed = 3,

    /// <summary>The user's way, for a workout with WorkoutOptions.RecordRoute.</summary>
    Route = 4,
}

/// <summary>The workouts that the watch the app runs on can record.</summary>
/// <remarks>
/// Watches differ, and an update of the watch can add some, so ask each time the app runs instead of storing the answer.
/// </remarks>
public sealed class WorkoutCapabilities
{
    private readonly IReadOnlyDictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>> _metrics;
    private readonly IReadOnlyCollection<ActivityType> _pausedTypes;

    internal WorkoutCapabilities(
        IReadOnlyDictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>> metrics,
        IReadOnlyCollection<ActivityType>? pausedTypes = null)
    {
        _pausedTypes = pausedTypes ?? [];
        // HealthService works the speed out of the distance when the watch doesn't tell it.
        _metrics = metrics.ToDictionary(
            type => type.Key,
            IReadOnlyCollection<WorkoutMetric> (type) => type.Value.Contains(WorkoutMetric.Distance)
                ? [.. type.Value.Union([WorkoutMetric.Speed])]
                : type.Value);
        ActivityTypes = [.. metrics.Keys.Order()];
    }

    /// <summary>
    /// The types that the watch has a kind of workout for. ActivityType.Unknown is a workout of no particular kind, for an
    /// activity that isn't among them.
    /// </summary>
    public IReadOnlyList<ActivityType> ActivityTypes { get; }

    /// <summary>Whether the watch has a kind of workout for a type.</summary>
    /// <param name="activityType">The type.</param>
    /// <returns>True when it has.</returns>
    public bool IsSupported(ActivityType activityType)
    {
        return _metrics.ContainsKey(activityType);
    }

    /// <summary>What the watch measures during a workout.</summary>
    /// <param name="activityType">The workout's type.</param>
    /// <returns>What it measures. Empty for a type that isn't supported.</returns>
    public IReadOnlyCollection<WorkoutMetric> GetMetrics(ActivityType activityType)
    {
        return _metrics.GetValueOrDefault(activityType) ?? [];
    }

    /// <summary>Whether the watch can pause a workout by itself while the user stands still, for WorkoutOptions.PauseAutomatically.</summary>
    /// <param name="activityType">The workout's type.</param>
    /// <returns>True when it can. Never on an Apple Watch, where only the user can turn it on.</returns>
    public bool CanPauseAutomatically(ActivityType activityType)
    {
        return _pausedTypes.Contains(activityType);
    }
}
