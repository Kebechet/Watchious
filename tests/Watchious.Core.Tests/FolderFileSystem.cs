using Watchious.Essentials;

namespace Watchious.Core.Tests;

internal sealed class FolderFileSystem(string folder, string? packageFolder = null) : IFileSystem
{
    public string CacheDirectory => folder;

    public string AppDataDirectory => folder;

    public Task<Stream> OpenAppPackageFileAsync(string filename)
    {
        return packageFolder is null
            ? throw new FileNotFoundException(null, filename)
            : Task.FromResult<Stream>(File.OpenRead(Path.Combine(packageFolder, filename)));
    }

    public Task<bool> AppPackageFileExistsAsync(string filename)
    {
        return Task.FromResult(packageFolder is not null && File.Exists(Path.Combine(packageFolder, filename)));
    }
}
