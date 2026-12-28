using System.Text.Json;

namespace Watchious.Glance;

// What the watch keeps of a complication. The readers: ComplicationEntry.java, ComplicationEntry.swift and the preview's glance.js. All of
// them are tested with tests/glance/complications.json.
internal sealed record ComplicationData(string Stamp, IReadOnlyList<ComplicationDataEntry> Entries)
{
    public static ComplicationData Create(string stamp, IReadOnlyList<ComplicationEntry> entries, DateTimeOffset now)
    {
        return new ComplicationData(stamp, [.. GlanceTimeline.TakeFrom(now, entries, entry => entry.Start).Select(ComplicationDataEntry.Create)]);
    }

    public static ComplicationData? Read(string? json)
    {
        return json is null ? null : JsonSerializer.Deserialize(json, GlanceJsonContext.Default.ComplicationData);
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, GlanceJsonContext.Default.ComplicationData);
    }
}

internal sealed record ComplicationDataEntry(GlanceDataText Text) : GlanceDataElement
{
    public long? Start { get; init; }

    public GlanceDataText? Title { get; init; }

    public GlanceDataText? LongText { get; init; }

    public double? Value { get; init; }

    public double? From { get; init; }

    public double? Through { get; init; }

    public string? Description { get; init; }

    public string? Route { get; init; }

    public static ComplicationDataEntry Create(ComplicationEntry entry)
    {
        var hasValue = entry.Value is not null;
        return WithIconOf(entry, new ComplicationDataEntry(GlanceDataText.Create(entry.Text)!)
        {
            Start = entry.Start?.ToUnixTimeMilliseconds(),
            Title = GlanceDataText.Create(entry.Title),
            LongText = GlanceDataText.Create(entry.LongText),
            Value = entry.Value,
            From = hasValue ? entry.From : null,
            Through = hasValue ? entry.Through : null,
            Description = entry.Description,
            Route = entry.Route,
        });
    }
}
