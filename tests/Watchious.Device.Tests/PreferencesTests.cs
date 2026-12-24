using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class PreferencesTests(IPreferences preferences) : IDisposable
{
    public void Dispose()
    {
        preferences.Clear();
    }

    public void EveryTypeComesBack()
    {
        // Act
        preferences.Set("text", "Žltý kôň 🐎");
        preferences.Set("yes", true);
        preferences.Set("int", int.MinValue);
        preferences.Set("long", long.MaxValue);
        preferences.Set("double", Math.PI);

        // Assert
        Assert.Equal("Žltý kôň 🐎", preferences.Get("text", ""));
        Assert.True(preferences.Get("yes", false));
        Assert.Equal(int.MinValue, preferences.Get("int", 0));
        Assert.Equal(long.MaxValue, preferences.Get("long", 0L));
        Assert.Equal(Math.PI, preferences.Get("double", 0d));
    }

    public void MissingOneGivesTheDefault()
    {
        // Assert
        Assert.False(preferences.ContainsKey("missing"));
        Assert.Equal("default", preferences.Get("missing", "default"));
        Assert.Equal(7, preferences.Get("missing", 7));
    }

    public void RemovedOneIsGone()
    {
        // Arrange
        preferences.Set("kept", 1);
        preferences.Set("removed", 2);

        // Act
        preferences.Remove("removed");

        // Assert
        Assert.False(preferences.ContainsKey("removed"));
        Assert.Equal(1, preferences.Get("kept", 0));
    }

    public void ClearRemovesAll()
    {
        // Arrange
        preferences.Set("first", 1);
        preferences.Set("second", "two");

        // Act
        preferences.Clear();

        // Assert
        Assert.False(preferences.ContainsKey("first"));
        Assert.False(preferences.ContainsKey("second"));
    }
}
