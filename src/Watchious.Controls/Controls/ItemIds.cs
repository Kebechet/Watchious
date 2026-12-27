using System.Globalization;
using System.Text;

namespace Watchious.Controls;

// Numbers the items of a list, so that the watch knows each one again wherever it moves, also the ones whose rows it doesn't have.
internal sealed class ItemIds<TItem>
{
    private static readonly object NullKey = new();

    private TItem[] _items = [];
    private int[] _ids = [];
    private Dictionary<int, int> _indexes = [];
    // By the item's key, and which one of the items with that key it is.
    private Dictionary<(object Key, int Occurrence), int> _known = [];
    private int _lastId;

    public int Count => _ids.Length;

    // The ids in the items' order, such as "1001-1020,1-1000". Null without any.
    public string? Ranges { get; private set; }

    public int this[int index] => _ids[index];

    // -1 when the item is gone.
    public int IndexOf(int id)
    {
        return _indexes.GetValueOrDefault(id, -1);
    }

    // Of an item that equals this one, or has its key. Null when there is none.
    public int? Find(TItem item, Func<TItem, object>? getKey)
    {
        return _known.TryGetValue((KeyOf(item, getKey), 0), out var id) ? id : null;
    }

    // False when it still has the same items in the same order.
    public bool Update(IReadOnlyList<TItem> items, Func<TItem, object>? getKey)
    {
        if (items.Count == _items.Length && items.SequenceEqual(_items))
        {
            return false;
        }

        _items = [.. items];
        _ids = new int[_items.Length];
        _indexes = new Dictionary<int, int>(_items.Length);
        var known = new Dictionary<(object, int), int>(_items.Length);
        var occurrences = new Dictionary<object, int>(_items.Length);
        for (var index = 0; index < _items.Length; index++)
        {
            var item = _items[index];
            var key = KeyOf(item, getKey);
            var occurrence = occurrences.GetValueOrDefault(key);
            occurrences[key] = occurrence + 1;
            if (!_known.TryGetValue((key, occurrence), out var id))
            {
                id = ++_lastId;
            }

            known.Add((key, occurrence), id);
            _ids[index] = id;
            _indexes.Add(id, index);
        }

        _known = known;
        Ranges = ToRanges(_ids);
        return true;
    }

    private static object KeyOf(TItem item, Func<TItem, object>? getKey)
    {
        return (getKey is null ? item : getKey(item)) ?? NullKey;
    }

    private static string? ToRanges(int[] ids)
    {
        var ranges = new StringBuilder();
        var start = 0;
        while (start < ids.Length)
        {
            var end = start;
            while (end + 1 < ids.Length && ids[end + 1] == ids[end] + 1)
            {
                end++;
            }

            ranges.Append(CultureInfo.InvariantCulture, $"{(start == 0 ? "" : ",")}{ids[start]}");
            if (end > start)
            {
                ranges.Append(CultureInfo.InvariantCulture, $"-{ids[end]}");
            }

            start = end + 1;
        }

        return ranges.Length == 0 ? null : ranges.ToString();
    }
}
