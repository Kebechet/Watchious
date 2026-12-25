using System.Text.Json;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class PackageFileTests(IFileSystem files)
{
    public async Task FileOfResourcesRawIsInTheApp()
    {
        // Act
        await using var stream = await files.OpenAppPackageFileAsync("seed.json");
        using var json = await JsonDocument.ParseAsync(stream);

        // Assert
        Assert.Equal("Žltý kôň", json.RootElement.GetProperty("name").GetString());
        var exists = await files.AppPackageFileExistsAsync("seed.json");
        Assert.True(exists);
    }

    public async Task FileInAFolderHasItsPath()
    {
        // Act
        await using var stream = await files.OpenAppPackageFileAsync("plans/Week 1.txt");
        using var reader = new StreamReader(stream);
        var text = await reader.ReadToEndAsync();

        // Assert
        Assert.Equal("nested", text.Trim());
    }

    public async Task MissingFileThrows()
    {
        // Assert
        foreach (var name in new[] { "missing.json", "Seed.json", "plans", "plans/missing.txt" })
        {
            var exists = await files.AppPackageFileExistsAsync(name);
            Assert.False(exists, name);
            await Assert.ThrowsAsync<FileNotFoundException>(async () => await files.OpenAppPackageFileAsync(name));
        }
    }
}
