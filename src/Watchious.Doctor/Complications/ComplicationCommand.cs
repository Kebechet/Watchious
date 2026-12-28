using System.Text;

namespace Watchious.Doctor.Complications;

/// <summary>Writes what a watch reads of the app's complications without starting the app.</summary>
public static class ComplicationCommand
{
    public static void Run(ComplicationSettings settings)
    {
        var files = settings.Platform == "watchOS" ? WatchOSComplicationFiles.Create(settings) : WearOSComplicationFiles.Create(settings);
        foreach (var (name, content) in files)
        {
            WriteIfChanged(Path.Combine(settings.Output, name), content.ReplaceLineEndings("\n"));
        }

        // Those of a complication or a language that the project had before.
        var written = files.Keys.Select(name => Path.GetFullPath(Path.Combine(settings.Output, name))).ToHashSet();
        foreach (var file in Directory.EnumerateFiles(settings.Output, "*", SearchOption.AllDirectories).ToList())
        {
            if (!written.Contains(Path.GetFullPath(file)))
            {
                File.Delete(file);
            }
        }
    }

    // The builds after it look at the time of the files.
    private static void WriteIfChanged(string path, string content)
    {
        if (File.Exists(path) && File.ReadAllText(path) == content)
        {
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
