namespace Watchious.Essentials;

/// <summary>MAUI Essentials' DistanceUnits, for Location.CalculateDistance.</summary>
public enum DistanceUnits
{
    /// <summary>1,000 metres.</summary>
    Kilometers,

    /// <summary>1,609.344 metres.</summary>
    Miles,
}

/// <summary>MAUI Essentials' distances between two positions.</summary>
public static class LocationExtensions
{
    // In kilometres, of a sphere, which is at most about half a percent off.
    private const double EarthRadius = 6371;
    private const double KilometersPerMile = 1.609344;

    /// <summary>How far another position is away, as the crow flies.</summary>
    /// <param name="start">From here.</param>
    /// <param name="end">To there.</param>
    /// <param name="units">The unit of the answer.</param>
    /// <returns>The distance in that unit.</returns>
    public static double CalculateDistance(this Location start, Location end, DistanceUnits units)
    {
        ArgumentNullException.ThrowIfNull(end);
        return start.CalculateDistance(end.Latitude, end.Longitude, units);
    }

    /// <summary>How far a point is away, as the crow flies.</summary>
    /// <param name="start">From here.</param>
    /// <param name="latitudeEnd">The point's latitude in degrees.</param>
    /// <param name="longitudeEnd">The point's longitude in degrees.</param>
    /// <param name="units">The unit of the answer.</param>
    /// <returns>The distance in that unit.</returns>
    public static double CalculateDistance(this Location start, double latitudeEnd, double longitudeEnd, DistanceUnits units)
    {
        ArgumentNullException.ThrowIfNull(start);
        var kilometers = CalculateKilometers(start.Latitude, start.Longitude, latitudeEnd, longitudeEnd);
        return units switch
        {
            DistanceUnits.Kilometers => kilometers,
            DistanceUnits.Miles => kilometers / KilometersPerMile,
            _ => throw new ArgumentOutOfRangeException(nameof(units), units, null),
        };
    }

    // The haversine formula, which stays exact for the few metres between two readings of a GPS.
    private static double CalculateKilometers(double latitudeStart, double longitudeStart, double latitudeEnd, double longitudeEnd)
    {
        var start = double.DegreesToRadians(latitudeStart);
        var end = double.DegreesToRadians(latitudeEnd);
        var north = Math.Sin((end - start) / 2);
        var east = Math.Sin(double.DegreesToRadians(longitudeEnd - longitudeStart) / 2);
        var chord = north * north + Math.Cos(start) * Math.Cos(end) * east * east;
        return 2 * EarthRadius * Math.Asin(Math.Min(1, Math.Sqrt(chord)));
    }
}
