namespace Watchious.Doctor.Glance;

/// <summary>Writes what a watch reads of the app's complications, cards and controls without starting the app.</summary>
public static class GlanceCommand
{
    private const string Code = "046";

    /// <returns>1 after errors, which it writes in MSBuild's format.</returns>
    public static int Run(GlanceSettings settings, TextWriter output)
    {
        var problems = settings.Controls is null ? [] : ControlsCheck.FindProblems(settings.Controls).ToList();
        foreach (var problem in problems)
        {
            output.WriteLine($"{settings.Controls!.Project} : error WATCHIOUS{Code}: Watchious: {problem} ({settings.Controls.HelpLink}{Code})");
        }

        if (problems.Count > 0)
        {
            return 1;
        }

        var files = settings.Platform == "watchOS" ? WatchOSGlanceFiles.Create(settings) : WearOSGlanceFiles.Create(settings);
        GeneratedFiles.Write(settings.Output, files);
        if (settings.Controls is not null)
        {
            Directory.CreateDirectory(settings.Controls.HostOutput);
            GeneratedFiles.Write(settings.Controls.HostOutput, new Dictionary<string, string>
            {
                ["ControlIntents.g.swift"] = WatchOSControlFiles.CreateHostIntents(settings.Controls),
            });
        }

        return 0;
    }
}
