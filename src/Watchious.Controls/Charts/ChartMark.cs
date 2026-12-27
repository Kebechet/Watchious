using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Charts;

/// <summary>The base of what a Chart shows.</summary>
public abstract class ChartMark : ComponentBase, IDisposable
{
    private protected ChartMark()
    {
    }

    [CascadingParameter]
    private Chart? Chart { get; set; }

    internal abstract MarkData Read();

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (Chart is null)
        {
            throw new InvalidOperationException($"A {GetType().Name.Split('`')[0]} needs a Chart around it.");
        }

        Chart.Show(this);
    }

    void IDisposable.Dispose()
    {
        Chart?.Remove(this);
        GC.SuppressFinalize(this);
    }
}

/// <summary>The base of the marks that show a value of each item.</summary>
/// <typeparam name="TItem">What the items are.</typeparam>
public abstract class ItemsMark<TItem> : ChartMark
{
    private protected ItemsMark()
    {
    }

    /// <summary>What the mark shows, such as the samples of a workout.</summary>
    [Parameter, EditorRequired]
    public IEnumerable<TItem>? Items { get; set; }

    /// <summary>Where an item is from left to right: a number, a time, or a category.</summary>
    [Parameter, EditorRequired]
    public Func<TItem, object?>? X { get; set; }

    /// <summary>Where an item is from the bottom to the top. An item without one isn't shown.</summary>
    [Parameter, EditorRequired]
    public Func<TItem, object?>? Y { get; set; }

    private protected List<MarkValue> ReadItems(Func<TItem, object?>? xEnd = null, Func<TItem, object?>? yEnd = null, Func<TItem, Brush?>? fill = null)
    {
        return Items is null || X is null || Y is null
            ? []
            : [.. Items.Select(item => new MarkValue(X(item), Y(item), xEnd?.Invoke(item), yEnd?.Invoke(item), fill?.Invoke(item)))];
    }
}

internal enum MarkKind
{
    Line,
    Area,
    Bar,
    Point,
    Rule,
}

internal sealed record MarkValue(object? X, object? Y, object? XEnd = null, object? YEnd = null, Brush? Fill = null);

// Size is a line's width, a point's diameter or the radius of a bar's corners.
internal sealed record MarkData(MarkKind Kind, IReadOnlyList<MarkValue> Values, Brush? Brush, double Size)
{
    public bool IsSmooth { get; init; }

    public IReadOnlyList<double>? Dashes { get; init; }

    public string? Text { get; init; }
}
