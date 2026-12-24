using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class SecureStorageTests(ISecureStorage storage) : IDisposable
{
    public void Dispose()
    {
        storage.RemoveAll();
    }

    public async Task ValueComesBack()
    {
        // Arrange
        var token = string.Concat(Enumerable.Repeat("Žltý kôň 🐎 ", 500));

        // Act
        await storage.SetAsync("token", "old");
        await storage.SetAsync("token", token);

        // Assert
        var stored = await storage.GetAsync("token");
        Assert.Equal(token, stored);
    }

    public async Task MissingOneIsNull()
    {
        // Assert
        var stored = await storage.GetAsync("missing");
        Assert.Null(stored);
        Assert.False(storage.Remove("missing"));
    }

    public async Task RemovedOneIsGone()
    {
        // Arrange
        await storage.SetAsync("kept", "1");
        await storage.SetAsync("removed", "2");

        // Act
        var isRemoved = storage.Remove("removed");

        // Assert
        Assert.True(isRemoved);
        var removed = await storage.GetAsync("removed");
        var kept = await storage.GetAsync("kept");
        Assert.Null(removed);
        Assert.Equal("1", kept);
    }

    public async Task RemoveAllRemovesAll()
    {
        // Arrange
        await storage.SetAsync("first", "1");
        await storage.SetAsync("second", "2");

        // Act
        storage.RemoveAll();

        // Assert
        var first = await storage.GetAsync("first");
        var second = await storage.GetAsync("second");
        Assert.Null(first);
        Assert.Null(second);
    }

    // As after the app's data came to another watch: https://developer.android.com/identity/data/autobackup
    public async Task ValueWithoutItsKeyIsNull()
    {
        // Arrange
        await storage.SetAsync("token", "old");
        Watch.LoseSecureStorageKey();

        // Act
        var lost = await storage.GetAsync("token");
        await storage.SetAsync("token", "new");

        // Assert
        Assert.Null(lost);
        var stored = await storage.GetAsync("token");
        Assert.Equal("new", stored);
    }
}
