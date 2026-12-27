using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Charts;

/// <summary>The area below a line, or between two of them with YEnd.</summary>
/// <typeparam name="TItem">What the items are.</typeparam>
public sealed class AreaMark<TItem> : ItemsMark<TItem>
{
    /// <summary>Where the area ends, for one between two lines. Without it that is at 0, or at the end of the chart nearest to it.</summary>
    [Parameter]
    public Func<TItem, object?>? YEnd { get; set; }

    /// <summary>
    /// What the area is filled with: a color or a gradient over the whole chart. Without one the theme's Primary, which lets the page
    /// show through.
    /// </summary>
    [Parameter]
    public Brush? Fill { get; set; }

    /// <summary>Whether its edge is a curve through the items, as a LineMark with IsSmooth.</summary>
    [Parameter]
    public bool IsSmooth { get; set; }

    internal override MarkData Read()
    {
        return new MarkData(MarkKind.Area, ReadItems(yEnd: YEnd), Fill, Size: 0) { IsSmooth = IsSmooth };
    }
}
