using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Glance;

// What every file of the watch has, whatever it shows: the version and the language of the app that wrote it.
internal sealed record GlanceStamp(string? Stamp)
{
    // Null without a file, and for another version's form.
    public static string? Read(string? json)
    {
        try
        {
            return json is null ? null : JsonSerializer.Deserialize(json, GlanceJsonContext.Default.GlanceStamp)?.Stamp;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

internal static class GlanceTimeline
{
    // The one that shows now, and the later ones, in their order.
    public static IEnumerable<TEntry> TakeFrom<TEntry>(DateTimeOffset now, IReadOnlyList<TEntry> entries, Func<TEntry, DateTimeOffset?> startOf)
    {
        var inOrder = entries.OrderBy(entry => startOf(entry) ?? DateTimeOffset.MinValue).ToList();
        var current = inOrder.FindLastIndex(entry => startOf(entry) is null || startOf(entry) <= now);
        return inOrder.Skip(Math.Max(current, 0));
    }
}

// Source-generated, so it works under NativeAOT on the watch.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(GlanceStamp))]
[JsonSerializable(typeof(ComplicationData))]
[JsonSerializable(typeof(GlanceCardData))]
[JsonSerializable(typeof(ControlToggleData))]
internal sealed partial class GlanceJsonContext : JsonSerializerContext;
