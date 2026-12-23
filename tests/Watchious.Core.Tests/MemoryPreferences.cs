using Watchious.Essentials;

namespace Watchious.Core.Tests;

internal sealed class MemoryPreferences : StringPreferences
{
    public Dictionary<string, string> Stored { get; } = [];

    public override bool ContainsKey(string key)
    {
        return Stored.ContainsKey(key);
    }

    public override void Remove(string key)
    {
        Stored.Remove(key);
    }

    public override void Clear()
    {
        Stored.Clear();
    }

    protected override string? GetString(string key)
    {
        return Stored.GetValueOrDefault(key);
    }

    protected override void SetString(string key, string value)
    {
        Stored[key] = value;
    }
}
