using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// The last of the first start: leaves what AfterRestartTests look for.
public sealed class BeforeRestart(IPreferences preferences, ISecureStorage storage, ILocalNotifications notifications)
{
    public async Task SomethingIsStored()
    {
        preferences.Set("restart", 7);
        await storage.SetAsync("restart", "secret");
        await Watch.AllowNotificationsAsync();
        await notifications.ShowAsync(new LocalNotification(9, "Restart", NotifyTime: DateTimeOffset.UtcNow.AddDays(1)));
    }
}

public sealed class AfterRestartTests(IPreferences preferences, ISecureStorage storage, ILocalNotifications notifications)
{
    public async Task WhatWasStoredIsStillThere()
    {
        // Act
        var secret = await storage.GetAsync("restart");
        var pending = await notifications.GetPendingAsync();

        // Assert
        Assert.Equal(7, preferences.Get("restart", 0));
        Assert.Equal("secret", secret);
        Assert.Equal(["Restart"], pending.Select(notification => notification.Title));
    }
}
