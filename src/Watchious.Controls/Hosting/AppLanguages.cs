using System.ComponentModel;
using System.Globalization;

namespace Watchious.Hosting;

// The app's languages, and which of them the user reads. Called by the platform hosts and the preview.
[EditorBrowsable(EditorBrowsableState.Never)]
public static class AppLanguages
{
    private static CultureInfo? _chosen;

    // The neutral one first, then those of the app's translations (Watchious.Sdk.Localization.targets). Empty without any.
    public static IReadOnlyList<string> All { get; } = Read(AppContext.GetData("Watchious.Languages") as string);

    // .NET takes the first of the user's languages, also when the app doesn't have it. The watch's own parts of the app, such as
    // its permission questions, come in the first one that the app has, so the pages use that one too. An app that sets the
    // default culture itself keeps its own.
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

    // Null when the app has none of the languages.
    public static CultureInfo? Find(IReadOnlyList<string> preferred, IReadOnlyList<string> languages)
    {
        return preferred.Select(FindCulture).FirstOrDefault(culture => culture is not null && IsOneOf(culture, languages));
    }

    // From a list with commas, such as sk-SK,en-GB.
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
