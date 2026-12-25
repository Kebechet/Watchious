namespace Watchious.Essentials;

// The files that the app's project has in Resources/Raw, by their path in that folder.
internal static class AppPackageFile
{
    // With / between the folders, as both watches have it.
    public static string GetPath(string filename)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filename);
        var path = filename.Replace('\\', '/');
        if (path.StartsWith('/') || path.Contains(':') || path.Split('/').Contains(".."))
        {
            throw new ArgumentException($"'{filename}' isn't a path in the project's Resources/Raw folder, such as \"plans/week.json\".", nameof(filename));
        }

        return path;
    }

    public static FileNotFoundException NotFound(string filename)
    {
        return new FileNotFoundException($"The app has no file '{filename}'. It has to be in its project's Resources/Raw folder, and upper and lower case count.", filename);
    }

    public static Stream Open(string folder, string filename)
    {
        return File.OpenRead(Find(folder, filename) ?? throw NotFound(filename));
    }

    // Compares the names itself: on Windows and on a Mac, so also in the watch simulator, File.Exists finds "Week.json" for
    // "week.json", which no watch does.
    public static string? Find(string folder, string filename)
    {
        var found = folder;
        foreach (var name in GetPath(filename).Split('/'))
        {
            var next = Directory.Exists(found) ? Directory.EnumerateFileSystemEntries(found).FirstOrDefault(entry => Path.GetFileName(entry) == name) : null;
            if (next is null)
            {
                return null;
            }

            found = next;
        }

        return File.Exists(found) ? found : null;
    }
}
