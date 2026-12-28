namespace Watchious.Doctor.AppIntents;

/// <summary>Writes the app's intents in Swift, from which Xcode's tools make what the watch reads without starting the app.</summary>
public static class AppIntentsCommand
{
    private const string Code = "045";

    /// <returns>1 after errors, which it writes in MSBuild's format.</returns>
    public static int Run(AppIntentsSettings settings, TextWriter output)
    {
        var problems = AppIntentsCheck.FindProblems(settings).ToList();
        foreach (var problem in problems)
        {
            output.WriteLine($"{settings.Project} : error WATCHIOUS{Code}: Watchious: {problem} ({settings.HelpLink}{Code})");
        }

        if (problems.Count > 0)
        {
            return 1;
        }

        GeneratedFiles.Write(settings.Output, AppIntentsFiles.Create(settings));
        return 0;
    }
}
