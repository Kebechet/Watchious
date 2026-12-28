namespace Watchious.Controls.Maps;

/// <summary>MAUI's Distance, for MapSpan.FromCenterAndRadius.</summary>
public readonly record struct Distance
{
    private const double MetersPerMile = 1609.344;

    /// <summary>A distance.</summary>
    /// <param name="meters">In metres.</param>
    /// <exception cref="ArgumentOutOfRangeException">It is negative, or no number.</exception>
    public Distance(double meters)
    {
        if (!(meters >= 0 && double.IsFinite(meters)))
        {
            throw new ArgumentOutOfRangeException(nameof(meters), meters, "A distance can't be negative.");
        }

        Meters = meters;
    }

    /// <summary>In metres.</summary>
    public double Meters { get; }

    /// <summary>In kilometres.</summary>
    public double Kilometers => Meters / 1000;

    /// <summary>In miles.</summary>
    public double Miles => Meters / MetersPerMile;

    /// <summary>A distance in metres.</summary>
    /// <param name="meters">How many.</param>
    /// <returns>The distance.</returns>
    public static Distance FromMeters(double meters)
    {
        return new Distance(meters);
    }

    /// <summary>A distance in kilometres.</summary>
    /// <param name="kilometers">How many.</param>
    /// <returns>The distance.</returns>
    public static Distance FromKilometers(double kilometers)
    {
        return new Distance(kilometers * 1000);
    }

    /// <summary>A distance in miles.</summary>
    /// <param name="miles">How many.</param>
    /// <returns>The distance.</returns>
    public static Distance FromMiles(double miles)
    {
        return new Distance(miles * MetersPerMile);
    }
}
