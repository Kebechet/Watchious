using Watchious.Doctor.AppIntents;
using Watchious.Tools;

namespace Watchious.Doctor.Glance;

/// <summary>What the project says about its controls for the Control Center (Kebechet.Watchious.Glance.targets).</summary>
public sealed record ControlsSettings
{
    /// <summary>The project, for the errors.</summary>
    public required string Project { get; init; }

    /// <summary>The page with the error codes, up to the number.</summary>
    public required string HelpLink { get; init; }

    /// <summary>The folder for the Swift that goes into the app, which has no other files.</summary>
    public required string HostOutput { get; init; }

    public required string NeutralLanguage { get; init; }

    /// <summary>The SF Symbols of Watchious's own icons.</summary>
    public required IReadOnlyDictionary<string, string> Symbols { get; init; }

    public required IReadOnlyList<ControlItem> Items { get; init; }

    /// <summary>The app's intents, which a control can run.</summary>
    public required IReadOnlyList<AppIntentItem> AppIntents { get; init; }

    /// <summary>Null for a project without controls.</summary>
    internal static ControlsSettings? Read(SettingsFile file)
    {
        var items = file.GetAll("control").Select(ControlItem.Read).ToList();
        if (items.Count == 0)
        {
            return null;
        }

        return new ControlsSettings
        {
            Project = file.Get("project")!,
            HelpLink = file.Get("help-link")!,
            HostOutput = file.Get("host-output")!,
            NeutralLanguage = file.Get("neutral-language")!,
            Symbols = AppIntentsSettings.ReadSymbols(File.ReadAllText(file.Get("symbols")!)),
            Items = items,
            AppIntents = [.. file.GetAll("app-intent").Select(AppIntentItem.Read)],
        };
    }

    /// <summary>The languages that one of them has texts in. One that runs an app intent has those of the intent.</summary>
    internal IEnumerable<string> Languages
    {
        get
        {
            var intents = Declarations.Select(control => control.AppIntent).ToHashSet();
            return Items.Select(item => item.Language)
                .Concat(AppIntents.Where(intent => intents.Contains(intent.Id)).Select(intent => intent.Language))
                .OfType<string>()
                .Distinct();
        }
    }

    /// <summary>The controls, each once.</summary>
    internal IEnumerable<ControlItem> Declarations => Items.Where(item => item.Language is null);

    internal AppIntentItem? FindAppIntent(string? id, string? language = null)
    {
        return AppIntents.FirstOrDefault(intent => intent.Id == id && intent.Language == language);
    }

    /// <summary>A control with the texts of a language, and what it takes from its app intent. A text without a translation stays as it is.</summary>
    internal ControlItem Complete(ControlItem declaration, string? language = null)
    {
        var translation = language is null ? null : Items.FirstOrDefault(item => item.Id == declaration.Id && item.Language == language);
        var intent = FindAppIntent(declaration.AppIntent);
        var intentTexts = language is null ? null : FindAppIntent(declaration.AppIntent, language);
        var hasSymbol = declaration.Icon is not null || declaration.AppleSymbol is not null;
        return declaration with
        {
            Title = translation?.Title ?? declaration.Title ?? intentTexts?.Title ?? intent?.Title,
            Description = translation?.Description ?? declaration.Description ?? intentTexts?.Description ?? intent?.Description,
            Icon = hasSymbol ? declaration.Icon : intent?.Icon,
            AppleSymbol = hasSymbol ? declaration.AppleSymbol : intent?.AppleSymbol,
        };
    }

    /// <summary>The SF Symbol of one, on or off. Null for none, or for an Icon that Watchious doesn't have.</summary>
    internal string? SymbolOf(string? icon, string? appleSymbol)
    {
        return appleSymbol ?? (icon is null ? null : Symbols.GetValueOrDefault(icon));
    }
}
