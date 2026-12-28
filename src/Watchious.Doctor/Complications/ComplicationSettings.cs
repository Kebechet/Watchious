using Watchious.Tools;

namespace Watchious.Doctor.Complications;

/// <summary>What the project says about its complications (Kebechet.Watchious.Glance.targets).</summary>
public sealed record ComplicationSettings
{
    /// <summary>Wear OS or watchOS.</summary>
    public required string Platform { get; init; }

    /// <summary>The folder for the files, which has no others.</summary>
    public required string Output { get; init; }

    public required string NeutralLanguage { get; init; }

    /// <summary>The App Group through which the watchOS extension gets what the app has written.</summary>
    public string? AppGroup { get; init; }

    /// <summary>The drawable for a complication without an Image in the watch's list, if the app has one.</summary>
    public string? AppIcon { get; init; }

    public required IReadOnlyList<ComplicationItem> Complications { get; init; }

    public static ComplicationSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        return new ComplicationSettings
        {
            Platform = file.Get("platform")!,
            Output = file.Get("output")!,
            NeutralLanguage = file.Get("neutral-language")!,
            AppGroup = file.Get("app-group"),
            AppIcon = file.Get("app-icon"),
            Complications = [.. file.GetAll("complication").Select(ComplicationItem.Read)],
        };
    }

    /// <summary>The languages that a complication has texts in, the neutral one first.</summary>
    internal IEnumerable<string> Languages => Complications.Select(item => item.Language ?? NeutralLanguage).Prepend(NeutralLanguage).Distinct();

    /// <summary>The complications, each once.</summary>
    internal IEnumerable<ComplicationItem> Declarations => Complications.Where(item => item.Language is null);

    /// <summary>A complication with the texts of a language. A text without a translation stays as it is.</summary>
    internal ComplicationItem Translate(ComplicationItem complication, string language)
    {
        var translation = Complications.FirstOrDefault(item => item.Id == complication.Id && item.Language == language);
        return complication with
        {
            Title = translation?.Title ?? complication.Title,
            Description = translation?.Description ?? complication.Description,
            PreviewText = translation?.PreviewText ?? complication.PreviewText,
        };
    }
}
