using System.Globalization;
using System.Text.Json.Nodes;

namespace Watchious.Doctor.Glance;

/// <summary>A WatchiousComplication or a WatchiousGlanceCard item of the project. One with a language has only its texts.</summary>
public sealed record GlanceItem(string Id, bool IsCard)
{
    public string? Language { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    /// <summary>ShortText, LongText, RangedValue, GoalProgress and Icon. None for a card.</summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    public string? Icon { get; init; }

    public string? AppleSymbol { get; init; }

    public string? MaterialIcon { get; init; }

    public string? Image { get; init; }

    public string? PreviewText { get; init; }

    public string? PreviewValue { get; init; }

    /// <summary>One of the app's images, for a Tile in the watch's list.</summary>
    public string? PreviewImage { get; init; }

    internal static GlanceItem Read(string line, bool isCard)
    {
        var fields = line.Split('\t');
        return new GlanceItem(fields[0], isCard)
        {
            Language = Field(1),
            Types = Field(2)?.Split('+') ?? [],
            Title = Field(3),
            Description = Field(4),
            Icon = Field(5),
            AppleSymbol = Field(6),
            MaterialIcon = Field(7),
            Image = Field(8),
            PreviewText = Field(9),
            PreviewValue = Field(10),
            PreviewImage = Field(11),
        };

        string? Field(int index)
        {
            return index < fields.Length && !string.IsNullOrWhiteSpace(fields[index]) ? fields[index].Trim() : null;
        }
    }

    /// <summary>
    /// What the watch's list of complications or widgets shows, in the form that the app writes (ComplicationData.cs, GlanceCardData.cs).
    /// </summary>
    internal string CreatePreview()
    {
        var hasRing = IsCard ? PreviewValue is not null : Types.Contains("RangedValue") || Types.Contains("GoalProgress");
        var entry = new JsonObject
        {
            [!IsCard ? "text" : hasRing ? "valueText" : "body"] = new JsonObject { ["text"] = PreviewText ?? "--" },
            ["title"] = new JsonObject { ["text"] = Title },
        };
        if (hasRing)
        {
            entry["value"] = PreviewValue is null ? 0.7 : double.Parse(PreviewValue, CultureInfo.InvariantCulture);
            entry["from"] = 0;
            entry["through"] = 1;
        }

        AddUnlessNull(entry, "icon", Icon);
        AddUnlessNull(entry, "appleSymbol", AppleSymbol);
        AddUnlessNull(entry, "materialIcon", MaterialIcon);
        AddUnlessNull(entry, "image", Image);
        return new JsonObject { ["entries"] = new JsonArray(entry) }.ToJsonString();
    }

    private static void AddUnlessNull(JsonObject entry, string name, string? value)
    {
        if (value is not null)
        {
            entry[name] = value;
        }
    }
}
