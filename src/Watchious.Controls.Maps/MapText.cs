using System.Globalization;
using System.Text;
using Watchious.Essentials;

namespace Watchious.Controls.Maps;

// Positions as the native maps read them (Map.swift, WatchiousMap.kt): in whole millionths of a degree, which is 11 centimetres.
internal static class MapText
{
    // A walk gets longer all the time. In pieces, only its last one goes to the watch again.
    public const int PositionsPerPiece = 100;

    private const double UnitsPerDegree = 1_000_000;

    // "48143500 17107700"
    public static string Of(Location location)
    {
        ThrowIfNoPosition(location, nameof(location));
        return $"{Format(Units(location.Latitude))} {Format(Units(location.Longitude))}";
    }

    // The middle and the size: "48143500 17107700 9000 13500"
    public static string Of(MapSpan span)
    {
        return $"{Of(span.Center)} {Format(Units(span.LatitudeDegrees))} {Format(Units(span.LongitudeDegrees))}";
    }

    // Each piece starts with a position, and has how far each next one is from the one before it: "48143500 17107700 12 -9 10 -8"
    public static IEnumerable<string> PiecesOf(IEnumerable<Location> path)
    {
        foreach (var piece in path.Chunk(PositionsPerPiece))
        {
            var text = new StringBuilder();
            var (latitude, longitude) = (0L, 0L);
            foreach (var location in piece)
            {
                ThrowIfNoPosition(location, nameof(path));
                var (nextLatitude, nextLongitude) = (Units(location.Latitude), Units(location.Longitude));
                text.Append(text.Length == 0 ? "" : " ")
                    .Append(CultureInfo.InvariantCulture, $"{nextLatitude - latitude} {nextLongitude - longitude}");
                (latitude, longitude) = (nextLatitude, nextLongitude);
            }

            yield return text.ToString();
        }
    }

    public static MapSpan ReadSpan(string text)
    {
        var values = text.Split(' ').Select(value => long.Parse(value, CultureInfo.InvariantCulture) / UnitsPerDegree).ToArray();
        return new MapSpan(new Location(values[0], values[1]), values[2], values[3]);
    }

    // NaN as well.
    public static void ThrowIfNoPosition(Location location, string parameter)
    {
        if (!(Math.Abs(location.Latitude) <= 90 && Math.Abs(location.Longitude) <= 180))
        {
            throw new ArgumentOutOfRangeException(
                parameter,
                FormattableString.Invariant($"{location.Latitude}, {location.Longitude}"),
                "A latitude is between -90 and 90 degrees, and a longitude between -180 and 180.");
        }
    }

    private static long Units(double degrees)
    {
        return (long)Math.Round(degrees * UnitsPerDegree);
    }

    private static string Format(long units)
    {
        return units.ToString(CultureInfo.InvariantCulture);
    }
}
