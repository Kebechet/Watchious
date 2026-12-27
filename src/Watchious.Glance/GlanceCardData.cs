using System.Text.Json;

namespace Watchious.Glance;

// What the watch keeps of a card. The readers: CardEntry.java, CardEntry.swift and the preview's glance.js. All of them are tested with
// tests/glance/cards.json.
internal sealed record GlanceCardData(string Stamp, IReadOnlyList<GlanceDataCard> Entries)
{
    public static GlanceCardData Create(string stamp, IReadOnlyList<GlanceCard> cards, DateTimeOffset now)
    {
        return new GlanceCardData(stamp, [.. GlanceTimeline.TakeFrom(now, cards, card => card.Start).Select(GlanceDataCard.Create)]);
    }

    public static GlanceCardData? Read(string? json)
    {
        return json is null ? null : JsonSerializer.Deserialize(json, GlanceJsonContext.Default.GlanceCardData);
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(this, GlanceJsonContext.Default.GlanceCardData);
    }
}

internal sealed record GlanceDataCard(GlanceDataText Title) : GlanceDataElement
{
    public long? Start { get; init; }

    public GlanceDataText? Body { get; init; }

    public double? Value { get; init; }

    public double? From { get; init; }

    public double? Through { get; init; }

    public GlanceDataText? ValueText { get; init; }

    public IReadOnlyList<GlanceDataRow>? Rows { get; init; }

    public IReadOnlyList<GlanceDataButton>? Buttons { get; init; }

    public string? Description { get; init; }

    public string? Route { get; init; }

    public static GlanceDataCard Create(GlanceCard card)
    {
        var hasValue = card.Value is not null;
        return WithIconOf(card, new GlanceDataCard(GlanceDataText.Create(card.Title)!)
        {
            Start = card.Start?.ToUnixTimeMilliseconds(),
            Body = GlanceDataText.Create(card.Body),
            Value = card.Value,
            From = hasValue ? card.From : null,
            Through = hasValue ? card.Through : null,
            ValueText = GlanceDataText.Create(card.ValueText),
            Rows = card.Rows.Count > 0 ? [.. card.Rows.Select(GlanceDataRow.Create)] : null,
            Buttons = card.Buttons.Count > 0 ? [.. card.Buttons.Select(GlanceDataButton.Create)] : null,
            Description = card.Description,
            Route = card.Route,
        });
    }
}

internal sealed record GlanceDataRow(GlanceDataText Text) : GlanceDataElement
{
    public GlanceDataText? Value { get; init; }

    public static GlanceDataRow Create(GlanceRow row)
    {
        return WithIconOf(row, new GlanceDataRow(GlanceDataText.Create(row.Text)!) { Value = GlanceDataText.Create(row.Value) });
    }
}

internal sealed record GlanceDataButton(string Text, string Route) : GlanceDataElement
{
    public static GlanceDataButton Create(GlanceButton button)
    {
        return WithIconOf(button, new GlanceDataButton(button.Text, button.Route));
    }
}
