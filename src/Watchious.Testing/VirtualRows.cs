using System.Globalization;

namespace Watchious.Testing;

// Which rows of a Virtualize the app has rendered (Virtualize.cs).
internal sealed class VirtualRows
{
    private readonly List<int> _ids;

    public VirtualRows(UiNode virtualize)
    {
        var ranges = (virtualize.Attributes.GetValueOrDefault("ItemIds") ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries)
            .Select(range => Array.ConvertAll(range.Split('-'), id => int.Parse(id, CultureInfo.InvariantCulture)));
        _ids = ranges.SelectMany(ends => Enumerable.Range(ends[0], ends[^1] - ends[0] + 1)).ToList();
        Count = _ids.Count;
        var firstId = virtualize.Children.FirstOrDefault()?.Attributes["ItemId"];
        First = firstId is null ? 0 : _ids.IndexOf(int.Parse(firstId, CultureInfo.InvariantCulture));
        Last = First + virtualize.Children.Count - 1;
    }

    // Of all the items.
    public int Count { get; }

    // From 0. The last one is before the first one when there is none.
    public int First { get; }

    public int Last { get; }

    public int IndexOf(int id)
    {
        return _ids.IndexOf(id);
    }

    public override string ToString()
    {
        return Count == 0 ? "no rows" : string.Create(CultureInfo.InvariantCulture, $"rows {First + 1} to {Last + 1} of {Count}");
    }
}
