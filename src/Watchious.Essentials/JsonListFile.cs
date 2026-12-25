using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Watchious.Essentials;

internal interface IListStore<T>
{
    List<T> Load();

    void Save(List<T> items);
}

// A list in the app's own data folder, which outlives the process and a restart of the watch. A file that can't be read counts
// as empty.
internal sealed class JsonListFile<T>(string path, JsonTypeInfo<List<T>> typeInfo) : IListStore<T>
{
    public List<T> Load()
    {
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize(File.ReadAllBytes(path), typeInfo) ?? [] : [];
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    // Written next to it first, so that a watch that loses power meanwhile keeps the old list.
    public void Save(List<T> items)
    {
        if (items.Count == 0)
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }

            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var newPath = path + ".new";
        File.WriteAllBytes(newPath, JsonSerializer.SerializeToUtf8Bytes(items, typeInfo));
        File.Move(newPath, path, overwrite: true);
    }
}
