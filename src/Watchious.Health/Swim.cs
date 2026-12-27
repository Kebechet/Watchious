using Kebechet.Types.Health.Enums;

namespace Watchious.Health;

/// <summary>
/// Where a swim takes place. A watch counts laps in a pool by its length, and uses other sensors in open water.
/// </summary>
public sealed record Swim
{
    private Swim(double? poolLengthMeters)
    {
        PoolLengthMeters = poolLengthMeters;
    }

    /// <summary>A swim in a lake, a river or the sea.</summary>
    public static Swim OpenWater { get; } = new(poolLengthMeters: null);

    /// <summary>The length of the pool in meters. Null in open water.</summary>
    public double? PoolLengthMeters { get; }

    /// <summary>A swim in a pool.</summary>
    /// <param name="lengthMeters">The length of the pool in meters.</param>
    /// <returns>The swim.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The length isn't above 0.</exception>
    public static Swim Pool(double lengthMeters)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lengthMeters);
        return new Swim(lengthMeters);
    }

    // The watches refuse a swim without its place.
    internal static void EnsureGiven(ActivityType activityType, Swim? swim, string parameterName)
    {
        if (activityType == ActivityType.Swimming && swim is null)
        {
            throw new ArgumentException(
                $"A swim needs {nameof(WorkoutOptions)}.{nameof(WorkoutOptions.Swim)}: {nameof(Swim)}.{nameof(Pool)} with the pool's length, or {nameof(Swim)}.{nameof(OpenWater)}.",
                parameterName);
        }
    }
}
