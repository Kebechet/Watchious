using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

// What the watch measures while a workout runs.
public enum WorkoutMetric
{
    HeartRate = 0,
    EnergyBurned = 1,
}

// The workouts that the watch the app runs on can record. Watches differ, and an update of the watch can add some, so ask each
// time the app runs instead of storing the answer.
public sealed class WorkoutCapabilities
{
    private readonly IReadOnlyDictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>> _metrics;

    internal WorkoutCapabilities(IReadOnlyDictionary<ActivityType, IReadOnlyCollection<WorkoutMetric>> metrics)
    {
        _metrics = metrics;
        ActivityTypes = [.. metrics.Keys.Order()];
    }

    // The types that the watch has a kind of workout for. ActivityType.Unknown is a workout of no particular kind, for an
    // activity that isn't among them.
    public IReadOnlyList<ActivityType> ActivityTypes { get; }

    public bool IsSupported(ActivityType activityType)
    {
        return _metrics.ContainsKey(activityType);
    }

    // Empty for a type that isn't supported.
    public IReadOnlyCollection<WorkoutMetric> GetMetrics(ActivityType activityType)
    {
        return _metrics.GetValueOrDefault(activityType) ?? [];
    }
}
