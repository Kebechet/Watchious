using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class NotificationTests(ILocalNotifications notifications) : IDisposable
{
    private static DateTimeOffset Tomorrow => DateTimeOffset.UtcNow.AddDays(1);

    public void Dispose()
    {
        notifications.CancelAll();
    }

    public async Task ScheduledOnesArePendingUntilCancelled()
    {
        // Arrange
        await AllowAsync();
        var first = new LocalNotification(1, "First", "Body", Tomorrow)
        {
            ChannelId = DeviceTestsApp.Channel,
            Route = "/sensor",
            Data = new Dictionary<string, string> { ["key"] = "value" },
        };

        // Act
        await notifications.ShowAsync(first);
        await notifications.ShowAsync(new LocalNotification(2, "Second", NotifyTime: Tomorrow));
        var pending = await notifications.GetPendingAsync();
        notifications.Cancel(1);
        var pendingAfterCancel = await notifications.GetPendingAsync();
        notifications.CancelAll();

        // Assert
        Assert.Equal([1, 2], pending.Select(notification => notification.Id).Order());
        var stored = pending.Single(notification => notification.Id == 1);
        Assert.Equal((first.Title, first.Body, first.ChannelId, first.Route), (stored.Title, stored.Body, stored.ChannelId, stored.Route));
        Assert.Equal("value", stored.Data?["key"]);
        Assert.Equal(first.NotifyTime!.Value.UtcDateTime, stored.NotifyTime!.Value.UtcDateTime, TimeSpan.FromSeconds(1));
        Assert.Equal([2], pendingAfterCancel.Select(notification => notification.Id));
        await Eventually.IsTrueAsync(async () => (await notifications.GetPendingAsync()).Count == 0);
    }

    public async Task SameIdReplaces()
    {
        // Arrange
        await AllowAsync();
        await notifications.ShowAsync(new LocalNotification(1, "Old", NotifyTime: Tomorrow));

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "New", NotifyTime: Tomorrow));

        // Assert
        var pending = await notifications.GetPendingAsync();
        Assert.Equal(["New"], pending.Select(notification => notification.Title));
    }

    public async Task DailyOneTellsItsNextTime()
    {
        // Arrange
        await AllowAsync();
        var yesterday = DateTimeOffset.Now.AddDays(-1).AddMinutes(10);

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "Daily", NotifyTime: yesterday) { Repeat = NotificationRepeat.Daily });

        // Assert
        var pending = await notifications.GetPendingAsync();
        var next = Assert.Single(pending).NotifyTime!.Value;
        Assert.Equal(yesterday.AddDays(1).UtcDateTime, next.UtcDateTime, TimeSpan.FromSeconds(1));
    }

    public async Task DueOneShowsAndIsNoLongerPending()
    {
        // Arrange
        await AllowAsync();

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "Now"));
        await notifications.ShowAsync(new LocalNotification(2, "Soon", NotifyTime: DateTimeOffset.UtcNow.AddSeconds(3)));

        // Assert
        // Without exact alarms, Wear OS may take its time.
        var time = notifications.CanScheduleExactAlarms ? TimeSpan.FromSeconds(20) : TimeSpan.FromSeconds(90);
        await Eventually.IsTrueAsync(async () => (await notifications.GetPendingAsync()).Count == 0, time);
        await Eventually.IsTrueAsync(async () => (await Watch.GetShownNotificationsAsync()).Count >= 2);
        var shown = await Watch.GetShownNotificationsAsync();
        Assert.Equal(["Now", "Soon"], shown.Order());
    }

    public async Task UnknownChannelIsRefused()
    {
        // Arrange
        var notification = new LocalNotification(1, "Title") { ChannelId = "unknown" };

        // Assert
        await Assert.ThrowsAsync<ArgumentException>(() => notifications.ShowAsync(notification));
    }

    private async Task AllowAsync()
    {
        await Watch.AllowNotificationsAsync();
        var isAllowed = await notifications.RequestPermissionAsync();
        Assert.True(isAllowed);
    }
}
