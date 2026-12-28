using Watchious.Essentials;

namespace Watchious.Controls.Maps;

/// <summary>MAUI's MapSpan: a part of the world, as a Map shows it.</summary>
/// <remarks>The map shows at least that. It has a shape of its own, so there is more to see beside it or above and below.</remarks>
public sealed class MapSpan : IEquatable<MapSpan>
{
    // Of a sphere, as Location.CalculateDistance has it.
    private const double MetersPerDegree = Math.PI * 6_371_000 / 180;

    // A metre. No map shows less.
    private const double SmallestSpan = 1 / MetersPerDegree;

    /// <summary>A part of the world around a position.</summary>
    /// <param name="center">Its middle.</param>
    /// <param name="latitudeDegrees">From its lower to its upper edge, up to 180 degrees.</param>
    /// <param name="longitudeDegrees">From its left to its right edge, up to 360 degrees.</param>
    /// <exception cref="ArgumentOutOfRangeException">The center is no position on earth.</exception>
    public MapSpan(Location center, double latitudeDegrees, double longitudeDegrees)
    {
        ArgumentNullException.ThrowIfNull(center);
        MapText.ThrowIfNoPosition(center, nameof(center));
        Center = center;
        LatitudeDegrees = Math.Clamp(latitudeDegrees, SmallestSpan, 180);
        LongitudeDegrees = Math.Clamp(longitudeDegrees, SmallestSpan, 360);
    }

    /// <summary>Its middle.</summary>
    public Location Center { get; }

    /// <summary>From its lower to its upper edge, in degrees.</summary>
    public double LatitudeDegrees { get; }

    /// <summary>From its left to its right edge, in degrees.</summary>
    public double LongitudeDegrees { get; }

    /// <summary>From its middle to the closest edge.</summary>
    public Distance Radius => new(Math.Min(LatitudeDegrees, LongitudeDegrees * Narrowing(Center.Latitude)) * MetersPerDegree / 2);

    /// <summary>What is around a position.</summary>
    /// <param name="center">The position.</param>
    /// <param name="radius">How far it goes in each direction.</param>
    /// <returns>That part of the world.</returns>
    public static MapSpan FromCenterAndRadius(Location center, Distance radius)
    {
        ArgumentNullException.ThrowIfNull(center);
        var degrees = 2 * radius.Meters / MetersPerDegree;
        // At a pole every distance goes around the world.
        return new MapSpan(center, degrees, Math.Min(360, degrees / Math.Max(Narrowing(center.Latitude), 1e-9)));
    }

    /// <summary>What shows all of some positions, with a little room around them.</summary>
    /// <param name="locations">At least one.</param>
    /// <returns>That part of the world: around a single position a kilometre in each direction.</returns>
    /// <exception cref="ArgumentException">There are none.</exception>
    public static MapSpan FromLocations(IEnumerable<Location> locations)
    {
        ArgumentNullException.ThrowIfNull(locations);
        var all = locations.ToList();
        if (all.Count == 0)
        {
            throw new ArgumentException("It needs at least one position.", nameof(locations));
        }

        if (all.Count == 1)
        {
            return FromCenterAndRadius(all[0], Distance.FromKilometers(1));
        }

        const double Room = 1.1;
        var south = all.Min(location => location.Latitude);
        var north = all.Max(location => location.Latitude);
        var west = all.Min(location => location.Longitude);
        var east = all.Max(location => location.Longitude);
        if (east - west > 180)
        {
            // It is shorter the other way around, over the 180th meridian.
            (west, east) = (
                all.Where(location => location.Longitude > 0).Min(location => location.Longitude),
                all.Where(location => location.Longitude <= 0).Max(location => location.Longitude) + 360);
        }

        var middle = (west + east) / 2;
        return new MapSpan(new Location((south + north) / 2, middle > 180 ? middle - 360 : middle), (north - south) * Room, (east - west) * Room);
    }

    /// <summary>The same middle from closer or from farther away.</summary>
    /// <param name="zoomFactor">2 shows half of it, 0.5 twice as much.</param>
    /// <returns>That part of the world.</returns>
    public MapSpan WithZoom(double zoomFactor)
    {
        if (!(zoomFactor > 0))
        {
            throw new ArgumentOutOfRangeException(nameof(zoomFactor), zoomFactor, "It has to be more than 0.");
        }

        return new MapSpan(Center, LatitudeDegrees / zoomFactor, LongitudeDegrees / zoomFactor);
    }

    /// <summary>Whether both show the same.</summary>
    /// <param name="other">The other one.</param>
    /// <returns>True when their middles and sizes are the same.</returns>
    public bool Equals(MapSpan? other)
    {
        return other is not null
            && Center.Latitude.Equals(other.Center.Latitude) && Center.Longitude.Equals(other.Center.Longitude)
            && LatitudeDegrees.Equals(other.LatitudeDegrees) && LongitudeDegrees.Equals(other.LongitudeDegrees);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        return Equals(obj as MapSpan);
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(Center.Latitude, Center.Longitude, LatitudeDegrees, LongitudeDegrees);
    }

    /// <inheritdoc />
    public override string ToString()
    {
        return FormattableString.Invariant($"{Center.Latitude}, {Center.Longitude}, {LatitudeDegrees}° x {LongitudeDegrees}°");
    }

    // How much shorter a degree from west to east is than one at the equator.
    private static double Narrowing(double latitude)
    {
        return Math.Cos(double.DegreesToRadians(latitude));
    }
}
