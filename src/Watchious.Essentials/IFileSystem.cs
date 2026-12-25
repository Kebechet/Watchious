namespace Watchious.Essentials;

// MAUI Essentials' IFileSystem: where the app keeps its files. The watch may clear the cache when its storage runs low;
// AppDataDirectory stays until the app is removed.
public interface IFileSystem
{
    string CacheDirectory { get; }

    string AppDataDirectory { get; }

    // A file of the project's Resources/Raw folder, by its path there, such as "seed.json" or "plans/week.json". On Wear OS the
    // stream only goes forward and doesn't know its length. Throws FileNotFoundException when the app has no such file.
    Task<Stream> OpenAppPackageFileAsync(string filename);

    Task<bool> AppPackageFileExistsAsync(string filename);
}
