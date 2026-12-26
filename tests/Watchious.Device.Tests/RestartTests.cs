using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// The last of the first start: leaves what AfterRestartTests look for.
public sealed class BeforeRestart(IPreferences preferences, ISecureStorage storage, IFileSystem files, ILocalNotifications notifications)
{
    public async Task SomethingIsStored()
    {
        preferences.Set("restart", 7);
        await storage.SetAsync("restart", "secret");
        await using var connection = await TestDatabase.CreateAsync(files, "restart.db");
        await using var insert = connection.CreateCommand();
        insert.CommandText = "insert into workouts (name, distance) values ('Before the restart', 5)";
        await insert.ExecuteNonQueryAsync();
        await Watch.AllowNotificationsAsync();
        await notifications.ShowAsync(new LocalNotification(9, "Restart", NotifyTime: DateTimeOffset.UtcNow.AddDays(1)));
    }
}

public sealed class AfterRestartTests(IPreferences preferences, ISecureStorage storage, IFileSystem files, ILocalNotifications notifications)
{
    public async Task WhatWasStoredIsStillThere()
    {
        // Act
        var secret = await storage.GetAsync("restart");
        await using var connection = await TestDatabase.OpenAsync(files, "restart.db");
        var workouts = await TestDatabase.ReadAsync(connection);
        var pending = await notifications.GetPendingAsync();

        // Assert
        Assert.Equal(7, preferences.Get("restart", 0));
        Assert.Equal("secret", secret);
        Assert.Equal([("Before the restart", 5)], workouts);
        Assert.Equal(["Restart"], pending.Select(notification => notification.Title));
    }
}
