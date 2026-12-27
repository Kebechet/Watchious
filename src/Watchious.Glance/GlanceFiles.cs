namespace Watchious.Glance;

// A file for each complication or card, in a folder that the process of the watch faces and Tiles can read too.
internal sealed class GlanceFiles(string folder)
{
    public string? Read(string id)
    {
        try
        {
            return File.ReadAllText(PathOf(id));
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public void Write(string id, string data)
    {
        Directory.CreateDirectory(folder);
        // The other process may read at any time, so it must never find half of a file.
        var written = PathOf(id) + ".new";
        File.WriteAllText(written, data);
        File.Move(written, PathOf(id), overwrite: true);
    }

    private string PathOf(string id)
    {
        return Path.Combine(folder, id + ".json");
    }
}
