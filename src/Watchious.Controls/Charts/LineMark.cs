using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Charts;

/// <summary>A line from item to item, such as the heart rate over a workout. An item without a Y leaves a gap in it.</summary>
/// <remarks>Of a line with thousands of items only the highest and lowest ones are sent to the watch, which can't show more of them.</remarks>
/// <typeparam name="TItem">What the items are.</typeparam>
public sealed class LineMark<TItem> : ItemsMark<TItem>
{
    /// <summary>What the line is drawn with: a color or a gradient over the whole chart. Without one the theme's Primary.</summary>
    [Parameter]
    public Brush? Stroke { get; set; }

    /// <summary>How wide the line is.</summary>
    [Parameter]
    public double StrokeThickness { get; set; } = 2;

    /// <summary>Makes it a dashed line: the lengths of a dash, a gap, the next dash and so on, each a multiple of StrokeThickness.</summary>
    [Parameter]
    public IReadOnlyList<double>? StrokeDashArray { get; set; }

    /// <summary>Whether it is a curve through the items, which never goes above or below them, instead of straight lines.</summary>
    [Parameter]
    public bool IsSmooth { get; set; }

    internal override MarkData Read()
    {
        return new MarkData(MarkKind.Line, ReadItems(), Stroke, StrokeThickness) { Dashes = StrokeDashArray, IsSmooth = IsSmooth };
    }
}
