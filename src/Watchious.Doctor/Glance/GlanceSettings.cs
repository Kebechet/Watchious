using Watchious.Tools;

namespace Watchious.Doctor.Glance;

/// <summary>What the project says about its complications, its cards and its controls (Kebechet.Watchious.Glance.targets).</summary>
public sealed record GlanceSettings
{
    /// <summary>Wear OS or watchOS.</summary>
    public required string Platform { get; init; }

    /// <summary>The folder for the files, which has no others.</summary>
    public required string Output { get; init; }

    public required string NeutralLanguage { get; init; }

    /// <summary>The App Group through which the watchOS extension gets what the app has written.</summary>
    public string? AppGroup { get; init; }

    /// <summary>Whether a card is relevant at a place.</summary>
    public bool UsesLocation { get; init; }

    /// <summary>The drawable for one without an Image in the watch's list, if the app has one.</summary>
    public string? AppIcon { get; init; }

    public required IReadOnlyList<GlanceItem> Items { get; init; }

    /// <summary>Null for a project without controls.</summary>
    public ControlsSettings? Controls { get; init; }

    public static GlanceSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        return new GlanceSettings
        {
            Platform = file.Get("platform")!,
            Output = file.Get("output")!,
            NeutralLanguage = file.Get("neutral-language")!,
            AppGroup = file.Get("app-group"),
            UsesLocation = file.Get("uses-location") is not null,
            AppIcon = file.Get("app-icon"),
            Items =
            [
                .. file.GetAll("complication").Select(line => GlanceItem.Read(line, isCard: false)),
                .. file.GetAll("card").Select(line => GlanceItem.Read(line, isCard: true)),
            ],
            Controls = ControlsSettings.Read(file),
        };
    }

    /// <summary>The languages that one of them has texts in, the neutral one first.</summary>
    internal IEnumerable<string> Languages =>
        Items.Select(item => item.Language ?? NeutralLanguage).Prepend(NeutralLanguage).Concat(Controls?.Languages ?? []).Distinct();

    /// <summary>The complications and the cards, each once.</summary>
    internal IEnumerable<GlanceItem> Declarations => Items.Where(item => item.Language is null);

    /// <summary>One of them with the texts of a language. A text without a translation stays as it is.</summary>
    internal GlanceItem Translate(GlanceItem declaration, string language)
    {
        var translation = Items.FirstOrDefault(item => item.Id == declaration.Id && item.IsCard == declaration.IsCard && item.Language == language);
        return declaration with
        {
            Title = translation?.Title ?? declaration.Title,
            Description = translation?.Description ?? declaration.Description,
            PreviewText = translation?.PreviewText ?? declaration.PreviewText,
        };
    }
}
