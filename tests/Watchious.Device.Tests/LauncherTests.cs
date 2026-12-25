using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// Nothing here may open another app, which would cover this one.
public sealed class LauncherTests(ILauncher launcher, IBrowser browser, IDeviceInfo device)
{
    public async Task PhoneNumberCanBeOpened()
    {
        // Act
        var canOpen = await launcher.CanOpenAsync(new Uri("tel:+421900123456"));

        // Assert
        Assert.True(canOpen);
    }

    // On Wear OS an app takes mailto: links, only to tell the user that there is none for them.
    public async Task LinksThatNoAppTakesAreRefused()
    {
        foreach (var link in new[] { "mailto:someone@example.com", "watchious-nobody:1" })
        {
            // Act
            var canOpen = await launcher.CanOpenAsync(new Uri(link));
            var isOpened = await launcher.OpenAsync(new Uri(link));

            // Assert
            Assert.False(canOpen, link);
            Assert.False(isOpened, link);
        }
    }

    public async Task WatchWithoutABrowserSaysSo()
    {
        // Act
        var isOpened = await browser.OpenAsync(new Uri("https://example.com"));

        // Assert
        Assert.False(isOpened);
    }

    // The emulator has no phone.
    public async Task PageIsOfferedOrFailsWithoutAPhone()
    {
        // Act
        var result = await launcher.OpenOnPhoneAsync(new Uri("https://example.com"));

        // Assert
        Assert.Equal(device.Platform == WatchPlatform.watchOS ? OpenOnPhoneResult.Offered : OpenOnPhoneResult.Failed, result);
    }
}
