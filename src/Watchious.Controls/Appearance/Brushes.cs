using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Watchious.Controls;

/// <summary>
/// What is behind a page or a control, under MAUI's names: a SolidColorBrush, LinearGradientBrush or RadialGradientBrush.
/// </summary>
/// <remarks>
/// A brush is immutable here: a page sets a new one to change its background, so the change raises PropertyChanged.
/// </remarks>
public abstract class Brush
{
    private protected Brush()
    {
    }

    /// <summary>A color alone is a brush too: Fill="Colors.Orange".</summary>
    /// <param name="color">The brush's color.</param>
    [return: NotNullIfNotNull(nameof(color))]
    public static implicit operator Brush?(Color? color)
    {
        return color is null ? null : new SolidColorBrush(color);
    }

    // The background as the hosts read it: a color (Color.ToProtocol), or "linear x1 y1 x2 y2" / "radial cx cy r" followed
    // by each stop's color and offset. Null for no background.
    internal abstract string? ToProtocol();

    // The colors it is made of; none for no background.
    internal abstract IReadOnlyList<Color> Colors { get; }

    // MAUI's rule: Background wins over BackgroundColor.
    internal static string? ToProtocol(Brush? background, Color? backgroundColor)
    {
        return background?.ToProtocol() ?? backgroundColor?.ToProtocol();
    }
}

/// <summary>A brush of one color. Equal when their colors are, as MAUI's.</summary>
public sealed class SolidColorBrush(Color color) : Brush
{
    /// <summary>The color of the whole surface.</summary>
    public Color Color { get; } = color;

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        var other = obj as SolidColorBrush;
        return other is not null && Color == other.Color;
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return Color.GetHashCode();
    }

    internal override string? ToProtocol()
    {
        return Color.ToProtocol();
    }

    internal override IReadOnlyList<Color> Colors => [Color];
}

/// <summary>
/// A color at an offset along the gradient, from 0 to 1. Equal when the colors are and the offsets nearly, as MAUI's.
/// </summary>
public sealed class GradientStop(Color color, float offset)
{
    /// <summary>The color at this place of the gradient.</summary>
    public Color Color { get; } = color;

    /// <summary>Where the color is on the gradient's way, from 0 to 1.</summary>
    public float Offset { get; } = float.IsNaN(offset) ? 0 : Math.Clamp(offset, 0, 1);

    /// <inheritdoc />
    public override bool Equals(object? obj)
    {
        var other = obj as GradientStop;
        return other is not null && Color == other.Color && Math.Abs(Offset - other.Offset) < 0.00001;
    }

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return Color.GetHashCode();
    }
}

/// <summary>A point relative to the page or control: (0, 0) its top left, (1, 1) its bottom right.</summary>
/// <remarks>In a right-to-left layout (FlowDirection) X starts at the right.</remarks>
public readonly record struct Point(double X, double Y);

/// <summary>A brush that goes from color to color: a LinearGradientBrush or a RadialGradientBrush.</summary>
public abstract class GradientBrush : Brush
{
    // A copy, so that a change to the caller's list can't change the brush without raising PropertyChanged.
    private protected GradientBrush(IReadOnlyList<GradientStop> gradientStops)
    {
        GradientStops = gradientStops.ToList().AsReadOnly();
    }

    /// <summary>The colors and their places.</summary>
    public IReadOnlyList<GradientStop> GradientStops { get; }

    internal override IReadOnlyList<Color> Colors => [.. GradientStops.Select(stop => stop.Color)];

    // A gradient with one stop is that stop's color. One without any is empty, as in MAUI: the page's BackgroundColor
    // shows instead, or the theme's background.
    private protected string? GradientToProtocol(string shape)
    {
        if (GradientStops.Count == 0)
        {
            return null;
        }

        if (GradientStops.Count == 1)
        {
            return GradientStops[0].Color.ToProtocol();
        }

        var builder = new StringBuilder(shape);
        foreach (var stop in GradientStops.OrderBy(stop => stop.Offset))
        {
            builder.Append(' ').Append(stop.Color.ToProtocol()).Append(' ').Append(Number(stop.Offset));
        }

        return builder.ToString();
    }

    // NaN or infinity, which no host could draw, as 0.
    private protected static string Number(double value)
    {
        return double.IsFinite(value) ? value.ToString("0.####", CultureInfo.InvariantCulture) : "0";
    }
}

/// <summary>
/// MAUI's LinearGradientBrush: from StartPoint to EndPoint, by default from the top left to the bottom right.
/// </summary>
public sealed class LinearGradientBrush(IReadOnlyList<GradientStop> gradientStops, Point startPoint, Point endPoint)
    : GradientBrush(gradientStops)
{
    /// <summary>
    /// A gradient from the top left to the bottom right corner, unless StartPoint and EndPoint say otherwise.
    /// </summary>
    /// <param name="gradientStops">The colors and their places.</param>
    public LinearGradientBrush(IReadOnlyList<GradientStop> gradientStops)
        : this(gradientStops, new Point(0, 0), new Point(1, 1))
    {
    }

    /// <summary>Where the gradient starts. The top left corner by default.</summary>
    public Point StartPoint { get; } = startPoint;

    /// <summary>Where the gradient ends. The bottom right corner by default.</summary>
    public Point EndPoint { get; } = endPoint;

    internal override string? ToProtocol()
    {
        return GradientToProtocol($"linear {Number(StartPoint.X)} {Number(StartPoint.Y)} {Number(EndPoint.X)} {Number(EndPoint.Y)}");
    }
}

/// <summary>
/// MAUI's RadialGradientBrush: circles around Center, with Radius a fraction of its longer side; by default from the middle,
/// 0.5 reaching the two edges across the longer side.
/// </summary>
public sealed class RadialGradientBrush(IReadOnlyList<GradientStop> gradientStops, Point center, double radius)
    : GradientBrush(gradientStops)
{
    /// <summary>A gradient from the middle outwards, unless Center and Radius say otherwise.</summary>
    /// <param name="gradientStops">The colors and their places.</param>
    public RadialGradientBrush(IReadOnlyList<GradientStop> gradientStops)
        : this(gradientStops, new Point(0.5, 0.5), 0.5)
    {
    }

    /// <summary>Where the gradient starts. The middle by default.</summary>
    public Point Center { get; } = center;

    /// <summary>How far the gradient reaches, 1 being the larger side of the surface. Half of it by default.</summary>
    public double Radius { get; } = double.IsNaN(radius) ? 0 : Math.Max(radius, 0);

    internal override string? ToProtocol()
    {
        return GradientToProtocol($"radial {Number(Center.X)} {Number(Center.Y)} {Number(Radius)}");
    }
}
