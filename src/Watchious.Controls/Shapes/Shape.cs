using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls.Shapes;

/// <summary>
/// The base of the shapes, under MAUI's names: Rectangle, RoundRectangle, Ellipse, Arc, Line and Path. They need a
/// @using Watchious.Controls.Shapes.
/// </summary>
/// <remarks>
/// A shape shows only what has a brush: its inside with Fill, its outline with Stroke. The outline is drawn within the shape's size.
/// Rectangle, RoundRectangle, Ellipse and Arc are as large as their WidthRequest and HeightRequest say, 40 without them, and a Line or
/// Path as its points need. With an Animation it moves to a new form and new colors. A shape that says something needs a Description
/// for VoiceOver and TalkBack.
/// </remarks>
public abstract class Shape : View
{
    private protected Shape()
    {
    }

    /// <summary>What the inside is filled with: a color or a gradient.</summary>
    [Parameter]
    public Brush? Fill { get; set; }

    /// <summary>What the outline is drawn with: a color or a gradient.</summary>
    [Parameter]
    public Brush? Stroke { get; set; }

    /// <summary>How wide the outline is.</summary>
    [Parameter]
    public double StrokeThickness { get; set; } = 1;

    /// <summary>
    /// Makes the outline a dashed one: the lengths of a dash, a gap, the next dash and so on, each a multiple of StrokeThickness.
    /// </summary>
    [Parameter]
    public IReadOnlyList<double>? StrokeDashArray { get; set; }

    /// <summary>How the ends of a Line, an Arc, an open Path and each dash look.</summary>
    [Parameter]
    public PenLineCap StrokeLineCap { get; set; }

    /// <summary>How the corners of the outline look.</summary>
    [Parameter]
    public PenLineJoin StrokeLineJoin { get; set; }

    // "rectangle" with the radii of its corners from the top left one clockwise, "ellipse", "arc" with its start and its length in degrees
    // clockwise from the top, or a PathGeometry.
    private protected abstract string ToGeometry();

    // How a Path gets into a size that isn't its own.
    private protected virtual Stretch Stretch => Stretch.None;

    /// <inheritdoc />
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Shape));
        builder.AddAttribute(1, "Geometry", ToGeometry());
        builder.AddAttribute(2, nameof(Stretch), Stretch == Stretch.None ? null : Stretch.ToString());
        builder.AddAttribute(3, nameof(Fill), Fill?.ToProtocol());
        builder.AddAttribute(4, nameof(Stroke), Stroke?.ToProtocol());
        builder.AddAttribute(5, nameof(StrokeThickness), StrokeThickness == 1 ? null : ProtocolValue.OfSize(StrokeThickness));
        builder.AddAttribute(6, nameof(StrokeDashArray), DashesToProtocol());
        builder.AddAttribute(7, nameof(StrokeLineCap), StrokeLineCap == PenLineCap.Flat ? null : StrokeLineCap.ToString());
        builder.AddAttribute(8, nameof(StrokeLineJoin), StrokeLineJoin == PenLineJoin.Miter ? null : StrokeLineJoin.ToString());
        AddViewAttributes(builder);
        builder.CloseElement();
    }

    // Android takes only pairs of a dash and a gap, and no pattern without a length.
    private string? DashesToProtocol()
    {
        if (StrokeDashArray is null || StrokeDashArray.Any(length => !double.IsFinite(length) || length < 0) || StrokeDashArray.Sum() <= 0)
        {
            return null;
        }

        var pairs = StrokeDashArray.Count % 2 == 0 ? StrokeDashArray : [.. StrokeDashArray, .. StrokeDashArray];
        return string.Join(' ', pairs.Select(Number));
    }

    // To a thousandth, which no screen shows, so that a computed form stays short.
    internal static string Number(double value)
    {
        return Rounded(value, digits: 3);
    }

    internal static string Rounded(double value, int digits)
    {
        // Adding 0 makes a 0 of -0.
        return double.IsFinite(value) ? (Math.Round(value, digits) + 0.0).ToString(CultureInfo.InvariantCulture) : "0";
    }
}
