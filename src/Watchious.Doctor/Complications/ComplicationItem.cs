using System.Globalization;
using System.Text.Json.Nodes;

namespace Watchious.Doctor.Complications;

/// <summary>A WatchiousComplication item of the project. One with a language has only its texts.</summary>
public sealed record ComplicationItem(string Id)
{
    public string? Language { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    /// <summary>ShortText, LongText, RangedValue, GoalProgress and Icon.</summary>
    public IReadOnlyList<string> Types { get; init; } = [];

    public string? Icon { get; init; }

    public string? AppleSymbol { get; init; }

    public string? MaterialIcon { get; init; }

    public string? Image { get; init; }

    public string? PreviewText { get; init; }

    public string? PreviewValue { get; init; }

    internal static ComplicationItem Read(string line)
    {
        var fields = line.Split('\t');
        return new ComplicationItem(fields[0])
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
        };

        string? Field(int index)
        {
            return index < fields.Length && !string.IsNullOrWhiteSpace(fields[index]) ? fields[index].Trim() : null;
        }
    }

    /// <summary>What the watch's list of complications shows, in the form that the app writes (ComplicationData.cs).</summary>
    internal string CreatePreview()
    {
        var entry = new JsonObject
        {
            ["text"] = new JsonObject { ["text"] = PreviewText ?? "--" },
            ["title"] = new JsonObject { ["text"] = Title },
        };
        if (Types.Contains("RangedValue") || Types.Contains("GoalProgress"))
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
