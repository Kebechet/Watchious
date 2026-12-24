namespace Watchious.Health;

// Where a swim takes place. A watch counts laps in a pool by its length, and uses other sensors in open water.
public sealed record Swim
{
    private Swim(double? poolLengthMeters)
    {
        PoolLengthMeters = poolLengthMeters;
    }

    public static Swim OpenWater { get; } = new(poolLengthMeters: null);

    // Null in open water.
    public double? PoolLengthMeters { get; }

    public static Swim Pool(double lengthMeters)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(lengthMeters);
        return new Swim(lengthMeters);
    }
}
