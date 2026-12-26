using System.ComponentModel;
using System.Globalization;

namespace Watchious.Hosting;

/// <summary>For the hosts and the preview: the app's languages, and which of them the user reads.</summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class AppLanguages
{
    private static CultureInfo? _chosen;

    /// <summary>The app's languages: the neutral one first, then those of the app's translations. Empty without any.</summary>
    // From Watchious.Sdk.Localization.targets.
    public static IReadOnlyList<string> All { get; } = Read(AppContext.GetData("Watchious.Languages") as string);

    /// <summary>Shows the app in the first of the user's languages that it has.</summary>
    /// <remarks>
    /// .NET takes the first of the user's languages, also when the app doesn't have it. The watch's own parts of the app, such
    /// as its permission questions, come in the first one that the app has, so the pages use that one too. An app that sets the
    /// default culture itself keeps its own.
    /// </remarks>
    /// <param name="preferred">The user's languages, the most wanted first.</param>
    public static void Use(IReadOnlyList<string> preferred)
    {
        if (!Equals(CultureInfo.DefaultThreadCurrentUICulture, _chosen))
        {
            return;
        }

        _chosen = Find(preferred, All);
        CultureInfo.DefaultThreadCurrentCulture = _chosen;
        CultureInfo.DefaultThreadCurrentUICulture = _chosen;
    }

    /// <summary>The first of the user's languages that the app has.</summary>
    /// <param name="preferred">The user's languages, the most wanted first.</param>
    /// <param name="languages">The app's languages.</param>
    /// <returns>Null when the app has none of the languages.</returns>
    public static CultureInfo? Find(IReadOnlyList<string> preferred, IReadOnlyList<string> languages)
    {
        return preferred.Select(FindCulture).FirstOrDefault(culture => culture is not null && IsOneOf(culture, languages));
    }

    /// <summary>Reads a list with commas, such as sk-SK,en-GB.</summary>
    /// <param name="languages">The list.</param>
    /// <returns>The languages.</returns>
    public static IReadOnlyList<string> Read(string? languages)
    {
        return languages?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];
    }

    // As ResourceManager looks for a text: sk-SK, then sk.
    private static bool IsOneOf(CultureInfo culture, IReadOnlyList<string> languages)
    {
        for (var candidate = culture; candidate.Name.Length > 0; candidate = candidate.Parent)
        {
            if (languages.Contains(candidate.Name, StringComparer.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static CultureInfo? FindCulture(string name)
    {
        // Android adds the user's regional settings to a language: sk-SK-u-mu-celsius.
        var language = name.Split("-u-")[0];
        try
        {
            return language.Length == 0 ? null : CultureInfo.GetCultureInfo(language);
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
