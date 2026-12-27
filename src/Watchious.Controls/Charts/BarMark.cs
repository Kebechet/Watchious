using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Charts;

/// <summary>A bar for each item, such as the steps of each day.</summary>
/// <remarks>
/// It goes up from 0, or to the right with a category as its Y. Bars at the same place are on top of each other. With XEnd or YEnd a bar
/// goes from one value to the other: the hours of a phase of sleep, or the lowest to the highest heart rate of a day.
/// </remarks>
/// <typeparam name="TItem">What the items are.</typeparam>
public sealed class BarMark<TItem> : ItemsMark<TItem>
{
    /// <summary>Where a bar that goes to the right ends. It begins at X then.</summary>
    [Parameter]
    public Func<TItem, object?>? XEnd { get; set; }

    /// <summary>Where a bar that goes up ends. It begins at Y then.</summary>
    [Parameter]
    public Func<TItem, object?>? YEnd { get; set; }

    /// <summary>What the bars are filled with: a color or a gradient over the whole chart. Without one the theme's Primary.</summary>
    [Parameter]
    public Brush? Fill { get; set; }

    /// <summary>A Fill of its own for an item, such as today's. Null for the one of all bars.</summary>
    [Parameter]
    public Func<TItem, Brush?>? ItemFill { get; set; }

    /// <summary>How round the bars' corners are.</summary>
    [Parameter]
    public double CornerRadius { get; set; } = 2;

    internal override MarkData Read()
    {
        return new MarkData(MarkKind.Bar, ReadItems(XEnd, YEnd, ItemFill), Fill, CornerRadius);
    }
}
