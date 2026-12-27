using Watchious.Controls.Shapes;

namespace Watchious.Controls.Graphics;

/// <summary>A form of lines and curves for a canvas, with the names of MAUI's. Each call goes on from the point where the last one ended.</summary>
public sealed class PathF
{
    internal PathGeometry Geometry { get; } = new();

    /// <summary>Goes to a point without drawing, where the next line or curve starts.</summary>
    /// <param name="x">How far to the right.</param>
    /// <param name="y">How far down.</param>
    /// <returns>This path.</returns>
    public PathF MoveTo(float x, float y)
    {
        Geometry.MoveTo(new Point(x, y));
        return this;
    }

    /// <summary>Goes to a point without drawing, where the next line or curve starts.</summary>
    /// <param name="point">The point.</param>
    /// <returns>This path.</returns>
    public PathF MoveTo(PointF point)
    {
        return MoveTo(point.X, point.Y);
    }

    /// <summary>Adds a straight line.</summary>
    /// <param name="x">How far to the right it ends.</param>
    /// <param name="y">How far down it ends.</param>
    /// <returns>This path.</returns>
    public PathF LineTo(float x, float y)
    {
        if (Geometry.IsEmpty)
        {
            return MoveTo(x, y);
        }

        Geometry.LineTo(new Point(x, y));
        return this;
    }

    /// <summary>Adds a straight line.</summary>
    /// <param name="point">Where it ends.</param>
    /// <returns>This path.</returns>
    public PathF LineTo(PointF point)
    {
        return LineTo(point.X, point.Y);
    }

    /// <summary>Adds a curve with one point that it bends towards (a quadratic one).</summary>
    /// <param name="cx">How far to the right that point is.</param>
    /// <param name="cy">How far down that point is.</param>
    /// <param name="x">How far to the right the curve ends.</param>
    /// <param name="y">How far down the curve ends.</param>
    /// <returns>This path.</returns>
    public PathF QuadTo(float cx, float cy, float x, float y)
    {
        StartAt(cx, cy);
        Geometry.QuadTo(new Point(cx, cy), new Point(x, y));
        return this;
    }

    /// <summary>Adds a curve with two points that it bends towards (a cubic one).</summary>
    /// <param name="c1X">How far to the right the first of them is.</param>
    /// <param name="c1Y">How far down the first of them is.</param>
    /// <param name="c2X">How far to the right the second of them is.</param>
    /// <param name="c2Y">How far down the second of them is.</param>
    /// <param name="x">How far to the right the curve ends.</param>
    /// <param name="y">How far down the curve ends.</param>
    /// <returns>This path.</returns>
    public PathF CurveTo(float c1X, float c1Y, float c2X, float c2Y, float x, float y)
    {
        StartAt(c1X, c1Y);
        Geometry.CurveTo(new Point(c1X, c1Y), new Point(c2X, c2Y), new Point(x, y));
        return this;
    }

    /// <summary>Adds a part of an ellipse's outline, with a straight line to its start.</summary>
    /// <param name="x1">The ellipse's left end.</param>
    /// <param name="y1">The ellipse's top end.</param>
    /// <param name="x2">The ellipse's right end.</param>
    /// <param name="y2">The ellipse's bottom end.</param>
    /// <param name="startAngle">Where it starts, in degrees counterclockwise from three o'clock.</param>
    /// <param name="endAngle">Where it ends, in degrees counterclockwise from three o'clock.</param>
    /// <param name="clockwise">Whether it goes clockwise from the start to the end.</param>
    /// <returns>This path.</returns>
    public PathF AddArc(float x1, float y1, float x2, float y2, float startAngle, float endAngle, bool clockwise)
    {
        Geometry.AddArc(x1, y1, x2 - x1, y2 - y1, -startAngle, Sweep(startAngle, endAngle, clockwise));
        return this;
    }

    /// <summary>Adds a straight line back to where this part of the path started.</summary>
    public void Close()
    {
        if (!Geometry.IsEmpty)
        {
            Geometry.Close();
        }
    }

    /// <summary>Adds a whole rectangle.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="w">How wide it is.</param>
    /// <param name="h">How high it is.</param>
    public void AppendRectangle(float x, float y, float w, float h)
    {
        AppendRoundedRectangle(x, y, w, h, 0);
    }

    /// <summary>Adds a whole rectangle with round corners.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="w">How wide it is.</param>
    /// <param name="h">How high it is.</param>
    /// <param name="cornerRadius">The radius of its corners.</param>
    public void AppendRoundedRectangle(float x, float y, float w, float h, float cornerRadius)
    {
        AppendRoundedRectangle(x, y, w, h, cornerRadius, cornerRadius, cornerRadius, cornerRadius);
    }

    /// <summary>Adds a whole rectangle with a radius for each corner.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="w">How wide it is.</param>
    /// <param name="h">How high it is.</param>
    /// <param name="topLeftCornerRadius">The radius at the top left.</param>
    /// <param name="topRightCornerRadius">The radius at the top right.</param>
    /// <param name="bottomLeftCornerRadius">The radius at the bottom left.</param>
    /// <param name="bottomRightCornerRadius">The radius at the bottom right.</param>
    public void AppendRoundedRectangle(
        float x,
        float y,
        float w,
        float h,
        float topLeftCornerRadius,
        float topRightCornerRadius,
        float bottomLeftCornerRadius,
        float bottomRightCornerRadius)
    {
        var largest = Math.Max(Math.Min(w, h) / 2, 0);
        var topLeft = Math.Clamp(topLeftCornerRadius, 0, largest);
        var right = x + w;
        var bottom = y + h;
        Geometry.MoveTo(new Point(x + topLeft, y));
        AddCorner(right, y, -1, 0, Math.Clamp(topRightCornerRadius, 0, largest), -90);
        AddCorner(right, bottom, -1, -1, Math.Clamp(bottomRightCornerRadius, 0, largest), 0);
        AddCorner(x, bottom, 0, -1, Math.Clamp(bottomLeftCornerRadius, 0, largest), 90);
        if (topLeft > 0)
        {
            AddCorner(x, y, 0, 0, topLeft, 180);
        }

        Geometry.Close();
    }

    /// <summary>Adds a whole ellipse.</summary>
    /// <param name="x">Its left end.</param>
    /// <param name="y">Its top end.</param>
    /// <param name="w">How wide it is.</param>
    /// <param name="h">How high it is.</param>
    public void AppendEllipse(float x, float y, float w, float h)
    {
        Geometry.MoveTo(new Point(x + w / 2, y));
        Geometry.AddArc(x, y, w, h, -90, 360);
        Geometry.Close();
    }

    /// <summary>Adds a whole circle.</summary>
    /// <param name="cx">How far to the right its middle is.</param>
    /// <param name="cy">How far down its middle is.</param>
    /// <param name="r">Its radius.</param>
    public void AppendCircle(float cx, float cy, float r)
    {
        AppendEllipse(cx - r, cy - r, 2 * r, 2 * r);
    }

    // How far a line goes around from one of MAUI's angles to the other, in degrees clockwise. MAUI draws nothing from 90 to -270, as both are
    // the same place; here that is the whole ring, which a progress of 100 % means.
    internal static double Sweep(double startAngle, double endAngle, bool clockwise)
    {
        var way = clockwise ? startAngle - endAngle : endAngle - startAngle;
        var rest = way % 360;
        var length = rest == 0 ? (way == 0 ? 0 : 360) : (rest + 360) % 360;
        return clockwise ? length : -length;
    }

    // MAUI starts a path that has no point yet at the first one it gets.
    private void StartAt(float x, float y)
    {
        if (Geometry.IsEmpty)
        {
            MoveTo(x, y);
        }
    }

    // The circle in a corner is beside it, by its diameter in these directions.
    private void AddCorner(float x, float y, int across, int down, float radius, double startAngle)
    {
        if (radius > 0)
        {
            Geometry.AddArc(x + 2 * across * radius, y + 2 * down * radius, 2 * radius, 2 * radius, startAngle, 90);
        }
        else
        {
            Geometry.LineTo(new Point(x, y));
        }
    }
}
