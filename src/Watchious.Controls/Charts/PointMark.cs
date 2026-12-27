using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Charts;

/// <summary>A point for each item.</summary>
/// <typeparam name="TItem">What the items are.</typeparam>
public sealed class PointMark<TItem> : ItemsMark<TItem>
{
    /// <summary>What the points are filled with: a color or a gradient over the whole chart. Without one the theme's Primary.</summary>
    [Parameter]
    public Brush? Fill { get; set; }

    /// <summary>How wide and high a point is.</summary>
    [Parameter]
    public double Size { get; set; } = 6;

    internal override MarkData Read()
    {
        return new MarkData(MarkKind.Point, ReadItems(), Fill, Size);
    }
}
