using System.Collections.Concurrent;
using Watchious.Essentials;

namespace Watchious.Navigation;

/// <summary>
/// Values that a page wants back when the watch ended the app in the background and the user opens it again, on the same page.
/// </summary>
/// <remarks>
/// <code>
/// [CascadingParameter] public IPageState State { get; set; } = default!;
/// protected override void OnInitialized() =&gt; count = State.Get("count", 0);
/// private void Increment() =&gt; State.Set("count", ++count);
/// </code>
/// Each page on the stack has its own, which goes away with it. For what the app keeps for good, use IPreferences.
/// </remarks>
public interface IPageState : IPreferences;

// Set by the page, and read by the host on another thread when the watch may end the app.
internal sealed class StoredPageState(IReadOnlyDictionary<string, string>? values = null) : StringPreferences, IPageState
{
    private readonly ConcurrentDictionary<string, string> _values = new(values ?? new Dictionary<string, string>());

    public IReadOnlyDictionary<string, string>? Values => _values.IsEmpty ? null : new Dictionary<string, string>(_values);

    public override bool ContainsKey(string key)
    {
        return _values.ContainsKey(key);
    }

    public override void Remove(string key)
    {
        _values.TryRemove(key, out _);
    }

    public override void Clear()
    {
        _values.Clear();
    }

    protected override string? GetString(string key)
    {
        return _values.GetValueOrDefault(key);
    }

    protected override void SetString(string key, string value)
    {
        _values[key] = value;
    }
}
