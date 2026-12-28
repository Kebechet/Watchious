using System.Text;

namespace Watchious.Doctor;

/// <summary>A folder of files that a build writes from the project, and nobody else.</summary>
public static class GeneratedFiles
{
    /// <summary>Writes the files that changed, as the builds after it look at their time, and deletes the ones that the project had before.</summary>
    public static void Write(string folder, IReadOnlyDictionary<string, string> files)
    {
        foreach (var (name, content) in files)
        {
            WriteIfChanged(Path.Combine(folder, name), content.ReplaceLineEndings("\n"));
        }

        var written = files.Keys.Select(name => Path.GetFullPath(Path.Combine(folder, name))).ToHashSet();
        foreach (var file in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).ToList())
        {
            if (!written.Contains(Path.GetFullPath(file)))
            {
                File.Delete(file);
            }
        }
    }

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
