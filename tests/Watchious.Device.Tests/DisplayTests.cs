using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class DisplayTests(IDeviceDisplay display)
{
    public void MainDisplayInfoIsTheSizeOfAWatch()
    {
        // Act
        var info = display.MainDisplayInfo;

        // Assert: from the smallest Apple Watch, 162x197 points, to beyond the largest watch there is.
        Assert.InRange(info.Density, 1, 4);
        Assert.InRange(info.Width / info.Density, 160, 300);
        Assert.InRange(info.Height / info.Density, 180, 300);
        Assert.Equal(info, display.MainDisplayInfo);
    }
}
