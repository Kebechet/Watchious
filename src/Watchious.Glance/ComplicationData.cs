using System.Text.Json;
using System.Text.Json.Serialization;
using Watchious.Controls;

namespace Watchious.Glance;

// What the watch keeps of a complication. The readers: ComplicationEntry.java, ComplicationEntry.swift and the preview's complications.js. All of
// them are tested with tests/complications/entries.json.
internal sealed record ComplicationData(string Stamp, IReadOnlyList<ComplicationDataEntry> Entries)
{
    // The one that shows now, and the later ones, in their order.
    public static ComplicationData Create(string stamp, IReadOnlyList<ComplicationEntry> entries, DateTimeOffset now)
    {
        var inOrder = entries.OrderBy(entry => entry.Start ?? DateTimeOffset.MinValue).ToList();
        var current = inOrder.FindLastIndex(entry => entry.Start is null || entry.Start.Value <= now);
        return new ComplicationData(stamp, [.. inOrder.Skip(Math.Max(current, 0)).Select(ComplicationDataEntry.Create)]);
    }

    public static ComplicationData? Read(string? json)
    {
        return json is null ? null : JsonSerializer.Deserialize(json, ComplicationJsonContext.Default.ComplicationData);
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, ComplicationJsonContext.Default.ComplicationData);
    }
}

// Times in milliseconds since 1970, in UTC.
internal sealed record ComplicationDataEntry(ComplicationDataText Text)
{
    public long? Start { get; init; }

    public ComplicationDataText? Title { get; init; }

    public ComplicationDataText? LongText { get; init; }

    public double? Value { get; init; }

    public double? From { get; init; }

    public double? Through { get; init; }

    public string? Icon { get; init; }

    public string? AppleSymbol { get; init; }

    public string? MaterialIcon { get; init; }

    public string? Image { get; init; }

    public string? Description { get; init; }

    public string? Route { get; init; }

    public static ComplicationDataEntry Create(ComplicationEntry entry)
    {
        var hasValue = entry.Value is not null;
        return new ComplicationDataEntry(ComplicationDataText.Create(entry.Text)!)
        {
            Start = entry.Start?.ToUnixTimeMilliseconds(),
            Title = ComplicationDataText.Create(entry.Title),
            LongText = ComplicationDataText.Create(entry.LongText),
            Value = entry.Value,
            From = hasValue ? entry.From : null,
            Through = hasValue ? entry.Through : null,
            Icon = entry.Icon?.ToString(),
            AppleSymbol = entry.AppleSymbol,
            MaterialIcon = entry.MaterialIcon,
            Image = entry.Image,
            Description = entry.Description,
            Route = entry.Route,
        };
    }
}

// Text has {0} in the place of the time that is left until End, or has passed since Start.
internal sealed record ComplicationDataText(string Text, long? End, long? Start)
{
    public static ComplicationDataText? Create(ComplicationText? text)
    {
        return text is null
            ? null
            : new ComplicationDataText(text.Text, text.End?.ToUnixTimeMilliseconds(), text.Start?.ToUnixTimeMilliseconds());
    }
}

// Source-generated, so it works under NativeAOT on the watch.
[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(ComplicationData))]
internal sealed partial class ComplicationJsonContext : JsonSerializerContext;
