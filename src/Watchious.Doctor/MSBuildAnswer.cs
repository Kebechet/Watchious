using System.Text.Json;

namespace Watchious.Doctor;

/// <summary>What dotnet msbuild -getProperty:... -getItem:... printed.</summary>
public sealed class MSBuildAnswer
{
    private readonly JsonElement _root;

    private MSBuildAnswer(JsonElement root)
    {
        _root = root;
    }

    /// <summary>Null when it printed errors instead.</summary>
    public static MSBuildAnswer? Parse(string output)
    {
        var start = output.IndexOf('{');
        if (start < 0)
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(output[start..]);
            return new MSBuildAnswer(document.RootElement.Clone());
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public string? Property(string name)
    {
        var hasValue = TryGet("Properties", name, out var value);
        var text = hasValue ? value.GetString() : null;
        return string.IsNullOrWhiteSpace(text) ? null : text;
    }

    public IReadOnlyList<string> Items(string name)
    {
        var hasItems = TryGet("Items", name, out var items);
        return hasItems ? [.. items.EnumerateArray().Select(item => item.GetProperty("Identity").GetString()!)] : [];
    }

    private bool TryGet(string group, string name, out JsonElement value)
    {
        value = default;
        return _root.TryGetProperty(group, out var values) && values.TryGetProperty(name, out value);
    }
}
