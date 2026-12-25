using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class AccessibilitySettingsTests(IAccessibilitySettings settings)
{
    // Some versions of Wear OS refuse to tell a new app about some of them.
    public void EverySettingCanBeRead()
    {
        // Act
        var isReduceMotionEnabled = settings.IsReduceMotionEnabled;

        // Assert: whether motion is reduced depends on the emulator, the others are off on a new watch.
        Assert.Equal(isReduceMotionEnabled, settings.IsReduceMotionEnabled);
        Assert.False(settings.IsReduceTransparencyEnabled);
        Assert.False(settings.IsHighContrastEnabled);
        Assert.False(settings.IsScreenReaderEnabled);
    }
}
