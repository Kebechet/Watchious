namespace Watchious.Controls.Shapes;

/// <summary>The radii of a RoundRectangle's corners, as MAUI's.</summary>
/// <param name="TopLeft">The radius at the top left.</param>
/// <param name="TopRight">The radius at the top right.</param>
/// <param name="BottomLeft">The radius at the bottom left.</param>
/// <param name="BottomRight">The radius at the bottom right.</param>
public readonly record struct CornerRadius(double TopLeft, double TopRight, double BottomLeft, double BottomRight)
{
    /// <summary>The same radius for all corners.</summary>
    /// <param name="uniformRadius">The radius.</param>
    public CornerRadius(double uniformRadius)
        : this(uniformRadius, uniformRadius, uniformRadius, uniformRadius)
    {
    }

    /// <summary>The same radius for all corners.</summary>
    /// <param name="uniformRadius">The radius.</param>
    public static implicit operator CornerRadius(double uniformRadius)
    {
        return new CornerRadius(uniformRadius);
    }

    internal string ToGeometry()
    {
        double[] clockwise = [TopLeft, TopRight, BottomRight, BottomLeft];
        return $"rectangle {string.Join(' ', clockwise.Select(radius => Shape.Number(double.IsFinite(radius) ? Math.Max(radius, 0) : 0)))}";
    }
}
