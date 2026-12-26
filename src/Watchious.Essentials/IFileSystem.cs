namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' IFileSystem: where the app keeps its files. The watch may clear the cache when its storage runs low;
/// AppDataDirectory stays until the app is removed.
/// </summary>
public interface IFileSystem
{
    /// <summary>A folder for files that the app can make again. The watch may delete them when it needs the space.</summary>
    string CacheDirectory { get; }

    /// <summary>A folder for the app's own files, which stay until the app is uninstalled.</summary>
    string AppDataDirectory { get; }

    /// <summary>Opens a file of the project's Resources/Raw folder.</summary>
    /// <remarks>On Wear OS the stream only goes forward and doesn't know its length.</remarks>
    /// <param name="filename">The file's path in that folder, such as "seed.json" or "plans/week.json".</param>
    /// <returns>The file, which the caller closes.</returns>
    /// <exception cref="FileNotFoundException">The app has no such file.</exception>
    Task<Stream> OpenAppPackageFileAsync(string filename);

    /// <summary>Whether the app has such a file from its Resources/Raw folder.</summary>
    /// <param name="filename">The file's path in that folder.</param>
    /// <returns>True when it is there.</returns>
    Task<bool> AppPackageFileExistsAsync(string filename);
}
