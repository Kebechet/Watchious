using System.Text.RegularExpressions;

namespace Watchious.Doctor.Glance;

/// <summary>Finds what Xcode would refuse without a word about the project, or a control that does nothing.</summary>
internal static partial class ControlsCheck
{
    /// <summary>What is wrong with the project's items, a sentence each.</summary>
    public static IEnumerable<string> FindProblems(ControlsSettings settings)
    {
        foreach (var group in settings.Items.GroupBy(item => (item.Id, item.Language)).Where(group => group.Count() > 1))
        {
            var language = group.Key.Language is null ? "without a Language" : $"with the Language {group.Key.Language}";
            yield return $"Two WatchiousControlWidget items {language} have the id {group.Key.Id}. Only one can have it.";
        }

        var ids = settings.Declarations.Select(declaration => declaration.Id).ToHashSet();
        foreach (var translation in settings.Items.Where(item => item.Language is not null && !ids.Contains(item.Id)))
        {
            yield return $"The WatchiousControlWidget {translation.Id} has only texts for a Language. Add one with its Title, without a Language.";
        }

        foreach (var problem in settings.Declarations.SelectMany(declaration => FindProblems(settings, declaration)))
        {
            yield return problem;
        }
    }

    private static IEnumerable<string> FindProblems(ControlsSettings settings, ControlItem declaration)
    {
        var name = $"The WatchiousControlWidget {declaration.Id}";
        if (!Id().IsMatch(declaration.Id))
        {
            yield return $"The id of a WatchiousControlWidget has only small letters, digits and _, and starts with a letter, not {declaration.Id}.";
        }

        if (declaration.IsToggle is not null && !bool.TryParse(declaration.IsToggle, out _))
        {
            yield return $"{name} has the IsToggle {declaration.IsToggle}. It must be true or false.";
        }
        else if (new[] { declaration.Route is not null, declaration.AppIntent is not null, declaration.IsOnOrOff }.Count(does => does) != 1)
        {
            yield return $"{name} needs one of these: a Route for the page that it opens, an AppIntent that it runs, or IsToggle=\"true\".";
        }

        if (declaration.Route?.StartsWith('/') == false)
        {
            yield return $"{name} has the Route {declaration.Route}. A route starts with /, such as /{declaration.Route}.";
        }

        if (declaration.AppIntent is not null && settings.FindAppIntent(declaration.AppIntent) is null)
        {
            yield return $"{name} runs the app intent {declaration.AppIntent}, which the project doesn't have. "
                + $"Add <WatchiousAppIntent Include=\"{declaration.AppIntent}\" Title=\"...\" /> of the package Kebechet.Watchious.AppIntents.";
            yield break;
        }

        var control = settings.Complete(declaration);
        if (control.Title is null)
        {
            yield return $"{name} needs a Title, under which the watch lists it.";
        }

        foreach (var (attribute, icon, appleSymbol) in new[] { ("Icon", control.Icon, control.AppleSymbol), ("OffIcon", control.OffIcon, control.OffAppleSymbol) })
        {
            if (appleSymbol is null && icon is not null && !settings.Symbols.ContainsKey(icon))
            {
                yield return $"{name} has the unknown {attribute} {icon}. Take one of Watchious.Controls.Icon, or an SF Symbol as {attribute.Replace("Icon", "AppleSymbol")}.";
            }
        }

        if (control.Icon is null && control.AppleSymbol is null)
        {
            yield return $"{name} needs an Icon or an AppleSymbol, which is often all that the watch shows of it.";
        }
    }

    [GeneratedRegex("^[a-z][a-z0-9_]*$")]
    private static partial Regex Id();
}
