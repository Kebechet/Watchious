namespace Watchious.Doctor.Glance;

/// <summary>Writes what a watch reads of the app's complications and cards without starting the app.</summary>
public static class GlanceCommand
{
    public static void Run(GlanceSettings settings)
    {
        var files = settings.Platform == "watchOS" ? WatchOSGlanceFiles.Create(settings) : WearOSGlanceFiles.Create(settings);
        GeneratedFiles.Write(settings.Output, files);
    }
}
