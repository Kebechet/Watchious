using System.Text.RegularExpressions;
using Watchious.Tools;

namespace Watchious.Doctor.AppIntents;

/// <summary>What the project says about its app intents (Kebechet.Watchious.AppIntents.targets).</summary>
public sealed partial record AppIntentsSettings
{
    /// <summary>The project, for the errors.</summary>
    public required string Project { get; init; }

    /// <summary>The page with the error codes, up to the number.</summary>
    public required string HelpLink { get; init; }

    /// <summary>The folder for the files, which has no others.</summary>
    public required string Output { get; init; }

    public required string NeutralLanguage { get; init; }

    /// <summary>The SF Symbols of Watchious's own icons.</summary>
    public required IReadOnlyDictionary<string, string> Symbols { get; init; }

    public required IReadOnlyList<AppIntentItem> Items { get; init; }

    public static AppIntentsSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        return new AppIntentsSettings
        {
            Project = file.Get("project")!,
            HelpLink = file.Get("help-link")!,
            Output = file.Get("output")!,
            NeutralLanguage = file.Get("neutral-language")!,
            Symbols = ReadSymbols(File.ReadAllText(file.Get("symbols")!)),
            Items = [.. file.GetAll("app-intent").Select(AppIntentItem.Read)],
        };
    }

    /// <summary>From Symbols.swift, which the host draws them with: lines such as "Run": "figure.run".</summary>
    public static IReadOnlyDictionary<string, string> ReadSymbols(string swift)
    {
        return SymbolLine().Matches(swift).ToDictionary(match => match.Groups[1].Value, match => match.Groups[2].Value);
    }

    /// <summary>The languages that one of them has texts in, the neutral one first.</summary>
    internal IEnumerable<string> Languages => Items.Select(item => item.Language ?? NeutralLanguage).Prepend(NeutralLanguage).Distinct();

    /// <summary>The intents, each once.</summary>
    internal IEnumerable<AppIntentItem> Declarations => Items.Where(item => item.Language is null);

    /// <summary>The texts of an intent in a language. A text without a translation stays as it is.</summary>
    internal AppIntentItem Translate(AppIntentItem declaration, string language)
    {
        var translation = Items.FirstOrDefault(item => item.Id == declaration.Id && item.Language == language);
        return declaration with
        {
            Title = translation?.Title ?? declaration.Title,
            Description = translation?.Description ?? declaration.Description,
            Phrases = [.. declaration.Phrases.Select((phrase, index) => translation?.Phrases.ElementAtOrDefault(index) ?? phrase)],
        };
    }

    /// <summary>The SF Symbol of an intent. Null for none, or for an Icon that Watchious doesn't have.</summary>
    internal string? SymbolOf(AppIntentItem declaration)
    {
        return declaration.AppleSymbol ?? (declaration.Icon is null ? null : Symbols.GetValueOrDefault(declaration.Icon));
    }

    [GeneratedRegex("""^\s*"(\w+)": "([\w.]+)",?\s*$""", RegexOptions.Multiline)]
    private static partial Regex SymbolLine();
}
