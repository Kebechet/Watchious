using Watchious.Essentials;
using Watchious.Glance;
using Xunit;

namespace Watchious.DeviceTests;

// The face of this app's project, which Wear OS 6 and later install with the app.
public sealed class WatchFaceTests(IWatchFace face)
{
    private const int WearOS6 = 36;

    public async Task FaceIsOnTheWatchAfterTheUsersYes()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(WearOS6))
        {
            // Act & Assert
            var state = await face.GetStateAsync();
            Assert.Equal(WatchFaceState.NotSupported, state);
            await Assert.ThrowsAsync<FeatureNotSupportedException>(() => face.ActivateAsync());
            return;
        }

        // Arrange
        await Eventually.IsTrueAsync(async () => await face.GetStateAsync() == WatchFaceState.Installed);

        // Act
        var isActive = await face.ActivateAsync();

        // Assert
        Assert.True(isActive);
        var after = await face.GetStateAsync();
        Assert.Equal(WatchFaceState.Active, after);
    }
}
