using System.Globalization;
using System.Xml;
using System.Xml.Linq;

namespace Watchious.Preview;

// Degrees and metres.
internal readonly record struct RoutePoint(double Latitude, double Longitude, double Altitude);

// Course in degrees from true north.
internal readonly record struct RoutePosition(RoutePoint Point, double Course);

// The way that the watch's user takes again and again: round and round when it ends where it starts, and there and back otherwise.
internal sealed class PreviewRoute
{
    private const double EarthRadius = 6_371_000;
    private const double RoundTripGap = 50;

    // The way from each point to the next, and how far the first one is from the start.
    private readonly List<(RoutePoint From, RoutePoint To, double Start, double Length)> _legs = [];
    private readonly RoutePoint _start;
    private readonly bool _isRoundTrip;

    public PreviewRoute(IReadOnlyList<RoutePoint> points)
    {
        _start = points[0];
        for (var i = 1; i < points.Count; i++)
        {
            Add(points[i - 1], points[i]);
        }

        var gap = Distance(points[^1], points[0]);
        _isRoundTrip = gap <= RoundTripGap && gap < Length / 4;
        if (_isRoundTrip)
        {
            Add(points[^1], points[0]);
        }
    }

    // For an app without a GPX file: once around on Tempelhofer Feld, the old airport in Berlin, 1 km.
    public static PreviewRoute BuiltIn { get; } = CreateCircle(new RoutePoint(52.4735, 13.4020, 48), radius: 1000 / Math.Tau);

    public double Length { get; private set; }

    // The points of a GPX file's tracks, or else of its routes. Throws FormatException or XmlException for another file.
    public static PreviewRoute Read(Stream gpx)
    {
        using var reader = XmlReader.Create(gpx);
        var elements = XDocument.Load(reader).Descendants().ToLookup(element => element.Name.LocalName);
        var points = (elements["trkpt"].Any() ? elements["trkpt"] : elements["rtept"]).Select(ReadPoint).ToList();
        return points.Count > 0 ? new PreviewRoute(points) : throw new FormatException("It has no track and no route.");
    }

    // After the distance in metres from the start, however often around that is.
    public RoutePosition At(double distance)
    {
        if (_legs.Count == 0)
        {
            return new RoutePosition(_start, 0);
        }

        var way = distance % (_isRoundTrip ? Length : 2 * Length);
        var isBack = way > Length;
        way = isBack ? 2 * Length - way : way;
        var (from, to, start, length) = _legs[FindLeg(way)];
        var part = Math.Clamp((way - start) / length, 0, 1);
        var point = new RoutePoint(
            from.Latitude + part * (to.Latitude - from.Latitude),
            Turn(from.Longitude + part * Turn(to.Longitude - from.Longitude)),
            from.Altitude + part * (to.Altitude - from.Altitude));
        return new RoutePosition(point, isBack ? Course(to, from) : Course(from, to));
    }

    private void Add(RoutePoint from, RoutePoint to)
    {
        var length = Distance(from, to);
        if (length == 0)
        {
            return;
        }

        _legs.Add((from, to, Length, length));
        Length += length;
    }

    private int FindLeg(double way)
    {
        var first = 0;
        var last = _legs.Count - 1;
        while (first < last)
        {
            var middle = (first + last + 1) / 2;
            if (_legs[middle].Start <= way)
            {
                first = middle;
            }
            else
            {
                last = middle - 1;
            }
        }

        return first;
    }

    private static RoutePoint ReadPoint(XElement point)
    {
        var altitude = point.Elements().FirstOrDefault(element => element.Name.LocalName == "ele")?.Value;
        return new RoutePoint(
            ReadNumber(point.Attribute("lat")?.Value, 90),
            ReadNumber(point.Attribute("lon")?.Value, 180),
            altitude is null ? 0 : ReadNumber(altitude, double.MaxValue));
    }

    private static double ReadNumber(string? text, double largest)
    {
        return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) && Math.Abs(number) <= largest
            ? number
            : throw new FormatException($"\"{text}\" can't be a point's latitude, longitude or elevation.");
    }

    private static PreviewRoute CreateCircle(RoutePoint center, double radius)
    {
        const int points = 72;
        return new PreviewRoute([.. Enumerable.Range(0, points).Select(i =>
        {
            var angle = Math.Tau * i / points;
            var north = radius * Math.Cos(angle) / EarthRadius;
            var east = radius * Math.Sin(angle) / (EarthRadius * Math.Cos(ToRadians(center.Latitude)));
            return new RoutePoint(center.Latitude + ToDegrees(north), center.Longitude + ToDegrees(east), center.Altitude + 5 * Math.Sin(angle));
        })]);
    }

    private static double Distance(RoutePoint from, RoutePoint to)
    {
        var north = Math.Sin(ToRadians(to.Latitude - from.Latitude) / 2);
        var east = Math.Sin(ToRadians(to.Longitude - from.Longitude) / 2);
        var part = north * north + Math.Cos(ToRadians(from.Latitude)) * Math.Cos(ToRadians(to.Latitude)) * east * east;
        return 2 * EarthRadius * Math.Asin(Math.Min(1, Math.Sqrt(part)));
    }

    private static double Course(RoutePoint from, RoutePoint to)
    {
        var east = ToRadians(Turn(to.Longitude - from.Longitude));
        var (fromNorth, toNorth) = (ToRadians(from.Latitude), ToRadians(to.Latitude));
        var y = Math.Sin(east) * Math.Cos(toNorth);
        var x = Math.Cos(fromNorth) * Math.Sin(toNorth) - Math.Sin(fromNorth) * Math.Cos(toNorth) * Math.Cos(east);
        return (ToDegrees(Math.Atan2(y, x)) + 360) % 360;
    }

    // To -180 to 180, as a route may cross the 180th meridian.
    private static double Turn(double degrees)
    {
        return degrees > 180 ? degrees - 360 : degrees < -180 ? degrees + 360 : degrees;
    }

    private static double ToRadians(double degrees)
    {
        return degrees * Math.PI / 180;
    }

    private static double ToDegrees(double radians)
    {
        return radians * 180 / Math.PI;
    }
}
