using System.Text;

namespace Watchious.Controls.Shapes;

// A path as the hosts draw it, made only of "M x y", "L x y", "C x1 y1 x2 y2 x y" and "Z" with absolute points, so that no host needs to
// know SVG's arcs, smooth curves and relative points. In front of them are how it is filled and its left, top, right and bottom end.
internal sealed class PathGeometry
{
    private readonly StringBuilder _commands = new();
    private double _left = double.PositiveInfinity;
    private double _top = double.PositiveInfinity;
    private double _right = double.NegativeInfinity;
    private double _bottom = double.NegativeInfinity;
    private Point _start;

    // Fills the parts that go around in the same direction as one. Otherwise what is in two of them stays empty, as a ring's middle.
    public bool IsNonzero { get; set; }

    // Where the next line or curve begins.
    public Point Current { get; private set; }

    public bool IsEmpty => _commands.Length == 0;

    public void MoveTo(Point point)
    {
        _start = point;
        Current = point;
        Append('M', point);
    }

    public void LineTo(Point point)
    {
        Include(Current);
        Include(point);
        Append('L', point);
        Current = point;
    }

    public void CurveTo(Point control1, Point control2, Point end)
    {
        Include(Current);
        Include(end);
        foreach (var time in Turns(Current.X, control1.X, control2.X, end.X).Concat(Turns(Current.Y, control1.Y, control2.Y, end.Y)))
        {
            Include(new Point(At(time, Current.X, control1.X, control2.X, end.X), At(time, Current.Y, control1.Y, control2.Y, end.Y)));
        }

        Append('C', control1, control2, end);
        Current = end;
    }

    public void QuadTo(Point control, Point end)
    {
        CurveTo(Between(Current, control, 2.0 / 3), Between(end, control, 2.0 / 3), end);
    }

    // SVG's arc (https://www.w3.org/TR/SVG2/implnote.html#ArcImplementationNotes): a part of an ellipse from the current point to the end.
    public void ArcTo(double radiusX, double radiusY, double rotation, bool isLarge, bool isClockwise, Point end)
    {
        if (Current == end)
        {
            return;
        }

        radiusX = Math.Abs(radiusX);
        radiusY = Math.Abs(radiusY);
        if (radiusX == 0 || radiusY == 0)
        {
            LineTo(end);
            return;
        }

        var (sin, cos) = Math.SinCos(rotation * Math.PI / 180);
        var halfX = (Current.X - end.X) / 2;
        var halfY = (Current.Y - end.Y) / 2;
        var x = cos * halfX + sin * halfY;
        var y = cos * halfY - sin * halfX;

        // Too small an ellipse grows until it reaches both points.
        var excess = Square(x / radiusX) + Square(y / radiusY);
        if (excess > 1)
        {
            radiusX *= Math.Sqrt(excess);
            radiusY *= Math.Sqrt(excess);
        }

        var distance = Square(radiusX * y) + Square(radiusY * x);
        var factor = Math.Sqrt(Math.Max((Square(radiusX * radiusY) - distance) / distance, 0)) * (isLarge == isClockwise ? -1 : 1);
        var centerX = factor * radiusX * y / radiusY;
        var centerY = -factor * radiusY * x / radiusX;
        var start = Math.Atan2((y - centerY) / radiusY, (x - centerX) / radiusX);
        var sweep = Math.Atan2((-y - centerY) / radiusY, (-x - centerX) / radiusX) - start;
        if (isClockwise && sweep < 0)
        {
            sweep += 2 * Math.PI;
        }
        else if (!isClockwise && sweep > 0)
        {
            sweep -= 2 * Math.PI;
        }

        var middle = Between(Current, end, 0.5);
        AddEllipseArc(
            (along, across) => new Point(
                middle.X + cos * (centerX + radiusX * along) - sin * (centerY + radiusY * across),
                middle.Y + sin * (centerX + radiusX * along) + cos * (centerY + radiusY * across)),
            start,
            sweep,
            end);
    }

    // A part of the ellipse in a rectangle, in degrees clockwise from three o'clock, with a line to its start.
    public void AddArc(double x, double y, double width, double height, double start, double sweep)
    {
        var first = PointAt(start);
        if (IsEmpty)
        {
            MoveTo(first);
        }
        else if (Math.Abs(Current.X - first.X) > 1e-3 || Math.Abs(Current.Y - first.Y) > 1e-3)
        {
            LineTo(first);
        }

        if (sweep != 0)
        {
            AddEllipseArc(ToPoint, start * Math.PI / 180, sweep * Math.PI / 180, PointAt(start + sweep));
        }

        Point PointAt(double degrees)
        {
            var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
            return ToPoint(cos, sin);
        }

        Point ToPoint(double along, double across) => new(x + width / 2 * (1 + along), y + height / 2 * (1 + across));
    }

    public void Close()
    {
        _commands.Append(" Z");
        Current = _start;
    }

    public string ToProtocol()
    {
        return ToProtocol(IsNonzero);
    }

    public string ToProtocol(bool isNonzero)
    {
        double[] bounds = _left <= _right ? [_left, _top, _right, _bottom] : [0, 0, 0, 0];
        return $"path {(isNonzero ? "Nonzero" : "EvenOdd")} {string.Join(' ', bounds.Select(Shape.Number))}{_commands}";
    }

    // At most a quarter of the ellipse for each curve, which can't be told from the real one then. toPoint gets a point of the unit circle.
    private void AddEllipseArc(Func<double, double, Point> toPoint, double start, double sweep, Point end)
    {
        var count = (int)Math.Ceiling(Math.Abs(sweep) / (Math.PI / 2) - 1e-9);
        var step = sweep / count;
        var reach = 4.0 / 3 * Math.Tan(step / 4);
        for (var index = 0; index < count; index++)
        {
            var (sin1, cos1) = Math.SinCos(start + index * step);
            var (sin2, cos2) = Math.SinCos(start + (index + 1) * step);
            CurveTo(
                toPoint(cos1 - reach * sin1, sin1 + reach * cos1),
                toPoint(cos2 + reach * sin2, sin2 - reach * cos2),
                index == count - 1 ? end : toPoint(cos2, sin2));
        }
    }

    private void Append(char command, params ReadOnlySpan<Point> points)
    {
        _commands.Append(' ').Append(command);
        foreach (var point in points)
        {
            _commands.Append(' ').Append(Shape.Number(point.X)).Append(' ').Append(Shape.Number(point.Y));
        }
    }

    private void Include(Point point)
    {
        _left = Math.Min(_left, point.X);
        _top = Math.Min(_top, point.Y);
        _right = Math.Max(_right, point.X);
        _bottom = Math.Max(_bottom, point.Y);
    }

    // The times between 0 and 1 at which a curve's coordinate turns around, which can be further out than both of its ends.
    private static IEnumerable<double> Turns(double start, double control1, double control2, double end)
    {
        var a = end - 3 * control2 + 3 * control1 - start;
        var b = 2 * (control2 - 2 * control1 + start);
        var c = control1 - start;
        double[] times = [];
        if (Math.Abs(a) < 1e-9)
        {
            times = b == 0 ? [] : [-c / b];
        }
        else if (b * b - 4 * a * c >= 0)
        {
            var root = Math.Sqrt(b * b - 4 * a * c);
            times = [(-b + root) / (2 * a), (-b - root) / (2 * a)];
        }

        return times.Where(time => time is > 0 and < 1);
    }

    private static double At(double time, double start, double control1, double control2, double end)
    {
        var rest = 1 - time;
        return rest * rest * rest * start + 3 * rest * rest * time * control1 + 3 * rest * time * time * control2 + time * time * time * end;
    }

    private static Point Between(Point from, Point to, double share)
    {
        return new Point(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share);
    }

    private static double Square(double value)
    {
        return value * value;
    }
}
