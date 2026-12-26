using System.Collections.Concurrent;
using Watchious.Essentials;

namespace Watchious.Preview;

// What an app keeps on its watch from one run to the next.
internal sealed class PreviewStorage(string? folder = null)
{
    // Of all page loads and live hosts.
    public static PreviewStorage Shared { get; } = new();

    public PreviewPreferences Preferences { get; } = new();

    public PreviewSecureStorage SecureStorage { get; } = new();

    // Where the app's files are. Null for a folder of the app's name under the computer's temporary folder.
    public string? Folder => folder;
}

internal sealed class PreviewSecureStorage : ISecureStorage
{
    private readonly ConcurrentDictionary<string, string> _values = new();

    public Task<string?> GetAsync(string key)
    {
        return Task.FromResult(_values.TryGetValue(key, out var value) ? value : null);
    }

    public Task SetAsync(string key, string value)
    {
        _values[key] = value;
        return Task.CompletedTask;
    }

    public bool Remove(string key)
    {
        return _values.TryRemove(key, out _);
    }

    public void RemoveAll()
    {
        _values.Clear();
    }
}

internal sealed class PreviewPreferences : StringPreferences
{
    private readonly ConcurrentDictionary<string, string> _values = new();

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
        return _values.TryGetValue(key, out var value) ? value : null;
    }

    protected override void SetString(string key, string value)
    {
        _values[key] = value;
    }
}
