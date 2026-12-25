using System.Globalization;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;

namespace Watchious.Controls;

// SwiftUI's Grid: GridRows whose cells line up in columns, with MAUI's ColumnDefinitions. A cell is placed within its column and row
// by its HorizontalOptions and VerticalOptions. A child that isn't a GridRow spans all columns.
public sealed class Grid : View
{
    // MAUI's, separated by commas: a width, Auto for that of the widest cell, or a share of the rest with *, so that 2* is twice as
    // wide as *. Columns without one are Auto.
    [Parameter]
    public string? ColumnDefinitions { get; set; }

    // Without it, the platform's default, as in a stack.
    [Parameter]
    public double? ColumnSpacing { get; set; }

    [Parameter]
    public double? RowSpacing { get; set; }

    // The space inside the control, around its content, on its background.
    [Parameter]
    public Thickness Padding { get; set; }

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(Grid));
        builder.AddAttribute(1, nameof(ColumnDefinitions), ToProtocol(ColumnDefinitions));
        builder.AddAttribute(2, nameof(ColumnSpacing), ProtocolValue.OfSize(ColumnSpacing));
        builder.AddAttribute(3, nameof(RowSpacing), ProtocolValue.OfSize(RowSpacing));
        builder.AddAttribute(4, nameof(Padding), Padding.ToProtocol());
        AddViewAttributes(builder);
        builder.AddContent(ContentSequence, ChildContent);
        builder.CloseElement();
    }

    // "Auto,*,2*,80" as "Auto 1* 2* 80".
    private static string? ToProtocol(string? columnDefinitions)
    {
        return string.IsNullOrWhiteSpace(columnDefinitions)
            ? null
            : string.Join(' ', columnDefinitions.Split(',', StringSplitOptions.TrimEntries).Select(column => ToProtocol(column, columnDefinitions)));
    }

    private static string ToProtocol(string column, string columnDefinitions)
    {
        if (column.Equals("Auto", StringComparison.OrdinalIgnoreCase))
        {
            return "Auto";
        }

        var isShare = column.EndsWith('*');
        var number = isShare ? column[..^1].TrimEnd() : column;
        if (isShare && number.Length == 0)
        {
            return "1*";
        }

        if (!double.TryParse(number, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var size) || !double.IsFinite(size) || (isShare && size == 0))
        {
            throw new FormatException(
                $"Not the ColumnDefinitions of a Grid: \"{columnDefinitions}\". \"{column}\" is neither Auto, a width such as 40, nor a share such as * or 2*.");
        }

        return ProtocolValue.Of(size) + (isShare ? "*" : "");
    }
}

// The cells of one row of a Grid, from the first column on.
public sealed class GridRow : ComponentBase
{
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, nameof(GridRow));
        builder.AddContent(1, ChildContent);
        builder.CloseElement();
    }
}
