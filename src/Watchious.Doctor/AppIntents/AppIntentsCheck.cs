using System.Text.RegularExpressions;

namespace Watchious.Doctor.AppIntents;

/// <summary>Finds what Xcode would refuse without a word about the project, or what Siri would never understand.</summary>
internal static partial class AppIntentsCheck
{
    // https://developer.apple.com/design/human-interface-guidelines/app-shortcuts
    private const int MostShortcuts = 10;

    /// <summary>What is wrong with the project's items, a sentence each.</summary>
    public static IEnumerable<string> FindProblems(AppIntentsSettings settings)
    {
        var declarations = settings.Declarations.ToList();
        foreach (var group in settings.Items.GroupBy(item => (item.Id, item.Language)).Where(group => group.Count() > 1))
        {
            var language = group.Key.Language is null ? "without a Language" : $"with the Language {group.Key.Language}";
            yield return $"Two WatchiousAppIntent items {language} have the id {group.Key.Id}. Only one can have it.";
        }

        foreach (var translation in settings.Items.Where(item => item.Language is not null))
        {
            var declaration = declarations.FirstOrDefault(item => item.Id == translation.Id);
            if (declaration is null)
            {
                yield return $"The WatchiousAppIntent {translation.Id} has only texts for a Language. Add one with its Title, without a Language.";
            }
            else if (translation.Phrases.Count > declaration.Phrases.Count)
            {
                yield return $"The WatchiousAppIntent {translation.Id} has {translation.Phrases.Count} Phrases for {translation.Language} and "
                    + $"{declaration.Phrases.Count} without a Language. Each translates the one in the same place.";
            }
        }

        foreach (var problem in declarations.SelectMany(declaration => FindProblems(settings, declaration)))
        {
            yield return problem;
        }

        foreach (var item in settings.Items)
        {
            foreach (var phrase in item.Phrases.Where(phrase => phrase.Split("{app}").Length != 2))
            {
                yield return $"The phrase \"{phrase}\" of the WatchiousAppIntent {item.Id} needs {{app}} once, in the place of the app's name, by which Siri knows whose it is.";
            }
        }

        foreach (var problem in FindActionButtonProblems(declarations))
        {
            yield return problem;
        }

        var shortcuts = declarations.Count(declaration => declaration.Phrases.Count > 0);
        if (shortcuts > MostShortcuts)
        {
            yield return $"{shortcuts} WatchiousAppIntent items have Phrases. Apple allows {MostShortcuts} in an app; the others are still in the Shortcuts app without them.";
        }
    }

    private static IEnumerable<string> FindProblems(AppIntentsSettings settings, AppIntentItem declaration)
    {
        if (!Id().IsMatch(declaration.Id))
        {
            yield return $"The id of a WatchiousAppIntent has only small letters, digits and _, and starts with a letter, not {declaration.Id}.";
        }

        if (declaration.Title is null)
        {
            yield return $"The WatchiousAppIntent {declaration.Id} needs a Title, under which the Shortcuts app lists it.";
        }

        if (declaration.OpensApp is not null && !bool.TryParse(declaration.OpensApp, out _))
        {
            yield return $"The OpensApp of the WatchiousAppIntent {declaration.Id} must be true or false, not {declaration.OpensApp}.";
        }

        if (declaration.AppleSymbol is null && declaration.Icon is not null && !settings.Symbols.ContainsKey(declaration.Icon))
        {
            yield return $"The WatchiousAppIntent {declaration.Id} has the unknown Icon {declaration.Icon}. Take one of Watchious.Controls.Icon, or an SF Symbol as AppleSymbol.";
        }
        else if (declaration.Phrases.Count > 0 && settings.SymbolOf(declaration) is null)
        {
            yield return $"The WatchiousAppIntent {declaration.Id} has Phrases, so it needs an Icon or an AppleSymbol, which the Shortcuts app shows.";
        }
    }

    private static IEnumerable<string> FindActionButtonProblems(IReadOnlyList<AppIntentItem> declarations)
    {
        string[] roles = [ActionButtonFiles.StartWorkout, ActionButtonFiles.PauseWorkout, ActionButtonFiles.ResumeWorkout];
        foreach (var declaration in declarations.Where(declaration => declaration.ActionButton is not null && !roles.Contains(declaration.ActionButton)))
        {
            yield return $"The WatchiousAppIntent {declaration.Id} has the ActionButton {declaration.ActionButton}. It must be {string.Join(", ", roles[..^1])} or {roles[^1]}.";
        }

        foreach (var start in With(ActionButtonFiles.StartWorkout).Where(start => start.OpensApp is null || !start.OpensApp.Equals("true", StringComparison.OrdinalIgnoreCase)))
        {
            yield return $"The WatchiousAppIntent {start.Id} starts a workout for the Action button, which opens the app, so it needs OpensApp=\"true\".";
        }

        var (pauses, resumes) = (With(ActionButtonFiles.PauseWorkout).Count(), With(ActionButtonFiles.ResumeWorkout).Count());
        if ((pauses, resumes) is not ((0, 0) or (1, 1)))
        {
            yield return $"{pauses} WatchiousAppIntent items have the ActionButton PauseWorkout and {resumes} ResumeWorkout. "
                + "The same press pauses a workout and resumes it, so an app has one of each, or none.";
        }

        IEnumerable<AppIntentItem> With(string role)
        {
            return declarations.Where(declaration => declaration.ActionButton == role);
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex Id();
}
