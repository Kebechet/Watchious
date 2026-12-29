using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The sample's reminder, which an Apple Watch shows with a view of the app's own (NextSetView.razor).
public class SampleReminderTests
{
    [Fact]
    public async Task Reminder_OnAnAppleWatch_ShowsTheSet_AndItsButtonKeepsTheReps()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.watchOS);
        var notification = await RemindAsync(watch);

        // Act
        await notification.Find<Button>("10 reps").TapAsync();

        // Assert
        notification.Find<Label>("Next set").Text.ShouldBe("Next set");
        notification.Find<Label>("3").Text.ShouldBe("3");
        notification.Find<Button>().Text.ShouldBe("11 reps");
        watch.Services.GetRequiredService<Reminders>().Reps.ShouldBe(11);
        watch.Notifications.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Reminder_OnWearOS_ShowsItsTexts()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.WearOS);

        // Act
        var notification = await RemindAsync(watch);

        // Assert
        notification.Notification.Body.ShouldBe("Set 3 is up");
        notification.Describe().ShouldBeEmpty();
    }

    [Fact]
    public async Task ServersNotification_WithoutASet_ShowsItsText()
    {
        // Arrange
        await using var watch = await StartAsync(WatchPlatform.watchOS);

        // Act
        await watch.Services.GetRequiredService<ILocalNotifications>()
            .ShowAsync(new LocalNotification(20, "From the server", "Time to train") { CategoryId = Reminders.CategoryId });

        // Assert
        var notification = watch.Notifications.ShouldHaveSingleItem();
        notification.FindAll<Label>().Select(label => label.Text).ShouldBe(["From the server", "Time to train"]);
        notification.FindAll<Button>().ShouldBeEmpty();
    }

    private static Task<TestWatch> StartAsync(WatchPlatform platform)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = platform });
    }

    private static async Task<TestNotification> RemindAsync(TestWatch watch)
    {
        await watch.Services.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(10, "Next set", "Set 3 is up")
        {
            CategoryId = Reminders.CategoryId,
            Data = new Dictionary<string, string> { [Reminders.SetKey] = "3" },
        });
        return watch.Notifications.ShouldHaveSingleItem();
    }
}
