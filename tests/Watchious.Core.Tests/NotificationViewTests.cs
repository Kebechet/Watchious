using System.Reflection;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Navigation;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The notifications that an Apple Watch shows with a view of the app's own. What the view sends is in tests/golden/notification-view.golden.
public partial class NotificationViewTests
{
    private const string Category = "set";

    [Fact]
    public async Task Notification_HasTheViewOfItsCategory_UntilItIsGone()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);

        // Act
        await ShowAsync(watch, 1, Category, "3");
        await ShowAsync(watch, 2, "other", "4");
        var shown = watch.Notifications.Select(notification => notification.Describe()).ToList();
        watch.Services.GetRequiredService<ILocalNotifications>().Cancel(1);

        // Assert
        shown.Count.ShouldBe(2);
        shown[0].ShouldContain("Set 3");
        shown[1].ShouldBeEmpty();
        watch.Services.GetRequiredService<NotificationViews>().Shown.ShouldBeEmpty();
    }

    [Fact]
    public async Task Notification_ShownAgain_HasOneViewWithItsNewData()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);

        // Act
        await ShowAsync(watch, 1, Category, "3");
        await ShowAsync(watch, 1, Category, "4");

        // Assert
        watch.Notifications.ShouldHaveSingleItem().FindAll<Button>().ShouldHaveSingleItem().Text.ShouldBe("Set 4");
        watch.Services.GetRequiredService<NotificationViews>().Shown.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Notification_IsNotOnTheAppsScreen()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);

        // Act
        await ShowAsync(watch, 1, Category, "3");

        // Assert
        watch.Describe().ShouldNotContain("Set 3");
        watch.FindAll<Button>("Set 3").ShouldBeEmpty();
    }

    [Fact]
    public async Task Notification_OnWearOS_HasNoView()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CreateApp, new TestWatchOptions { Platform = WatchPlatform.WearOS });

        // Act
        await ShowAsync(watch, 1, Category, "3");

        // Assert
        watch.Notifications.ShouldHaveSingleItem().Describe().ShouldBeEmpty();
        watch.Services.GetRequiredService<NotificationViews>().Shown.ShouldBeEmpty();
    }

    [Fact]
    public async Task ButtonOfAnInteractiveView_Works_AndTheNotificationStays()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);
        await ShowAsync(watch, 1, Category, "3");
        var notification = watch.Notifications.Single();

        // Act
        await notification.Find<Button>("Set 3").TapAsync();

        // Assert
        notification.Find<Label>("1").Text.ShouldBe("1");
        watch.Notifications.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task ButtonOfAnotherView_CantBeTapped()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);
        await ShowAsync(watch, 1, "quiet", "3");

        // Act
        var button = watch.Notifications.Single().Find<Button>("Set 3");

        // Assert
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => button.TapAsync());
        exception.Message.ShouldContain("isInteractive: true");
    }

    [Fact]
    public async Task Find_InANotificationWithoutAView_SaysSo()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);
        await ShowAsync(watch, 1, "other", "3");
        await ShowAsync(watch, 2, Category, "3");

        // Act
        var withoutAView = Should.Throw<ControlNotFoundException>(() => watch.Notifications[0].Find<Button>());
        var withoutTheText = Should.Throw<ControlNotFoundException>(() => watch.Notifications[1].Find<Button>("Set 5"));

        // Assert
        withoutAView.Message.ShouldContain("has no view");
        withoutTheText.Message.ShouldContain("It shows:");
        withoutTheText.Message.ShouldContain("Set 3");
    }

    [Fact]
    public async Task Find_WithSeveralThatFit_SaysSo()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);
        await ShowAsync(watch, 1, Category, "3");

        // Act
        var find = () => watch.Notifications.Single().Find<Label>();

        // Assert
        find.ShouldThrow<ControlNotFoundException>().Message.ShouldContain("2 of these");
    }

    [Fact]
    public async Task View_GetsAllThatTheNotificationSays()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);

        // Act
        await watch.Services.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(7, "Next set", "Set 3 is up")
        {
            Subtitle = "Back squat",
            CategoryId = Category,
            Data = new Dictionary<string, string> { ["set"] = "3" },
        });

        // Assert
        var content = watch.Services.GetRequiredService<NotificationViews>().Shown.ShouldHaveSingleItem().Content;
        (content.Id, content.Title, content.Subtitle, content.Body, content.CategoryId, content.Data["set"])
            .ShouldBe((7, "Next set", "Back squat", "Set 3 is up", Category, "3"));
    }

    [Fact]
    public async Task FailingView_ShowsNoLineForAnEmptyText()
    {
        // Arrange
        var host = new GoldenHost("A notification with a title alone.");
        await using var app = CreateApp();
        await app.StartAsync(host);

        // Act
        app.Services.GetRequiredService<NotificationViews>().Show(1, new NotificationContent(1, "Well done", Category) { Subtitle = "", Body = "" });

        // Assert
        host.Tree.Root.Descendants().Single(node => node.Type == "Notification")
            .Descendants().Where(node => node.Type == "Label").Select(node => node.Content).ShouldBe(["Well done"]);
    }

    [Fact]
    public async Task FailingView_FailsTheTest()
    {
        // Arrange
        await using var watch = await StartAsync(CreateApp);

        // Act
        await watch.Services.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(1, "Next set", "Set 3 is up") { CategoryId = Category });
        var find = () => watch.Notifications.Single().FindAll<Label>();

        // Assert
        find.ShouldThrow<AppErrorException>().InnerException.ShouldBeOfType<KeyNotFoundException>();
    }

    [Fact]
    public async Task App_ThatHasEnded_NoLongerListens()
    {
        // Arrange
        var watch = await StartAsync(CreateApp);
        var views = watch.Services.GetRequiredService<NotificationViews>();
        var listeners = typeof(NotificationViews).GetField(nameof(NotificationViews.Changed), BindingFlags.Instance | BindingFlags.NonPublic)!;
        listeners.GetValue(views).ShouldNotBeNull();

        // Act
        await watch.DisposeAsync();

        // Assert
        listeners.GetValue(views).ShouldBeNull();
        Should.NotThrow(() => views.Show(1, new NotificationContent(1, "Next set", Category)));
    }

    [Fact]
    public void SecondViewOfACategory_IsRefused()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder().AddNotificationView<GoldenNotificationView>(Category);

        // Act
        var add = () => builder.AddNotificationView<GoldenNotificationView>(Category);

        // Assert
        add.ShouldThrow<ArgumentException>().Message.ShouldContain($"'{Category}'");
    }

    [Fact]
    public void ViewWithoutACategory_IsRefused()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();

        // Act
        var add = () => builder.AddNotificationView<GoldenNotificationView>("");

        // Assert
        add.ShouldThrow<ArgumentException>().ParamName.ShouldBe("categoryId");
    }

    [Fact]
    public void ViewOfAnUnknownCategory_IsRefusedAtTheStart()
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<DialogPage>()
            .ConfigureNotifications(notifications => notifications.AddCategory("other"))
            .AddNotificationView<GoldenNotificationView>(Category);

        // Act
        var build = builder.Build;

        // Assert
        build.ShouldThrow<InvalidOperationException>().Message.ShouldContain($"no notification category '{Category}'");
    }

    [Theory]
    [InlineData(NotificationViews.MaximumCount, false)]
    [InlineData(NotificationViews.MaximumCount + 1, true)]
    public void MoreViewsThanTheWatchHasRoomFor_AreRefusedAtTheStart(int count, bool isRefused)
    {
        // Arrange
        var categories = Enumerable.Range(0, count).Select(number => $"category-{number}").ToList();
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<DialogPage>();
        builder.ConfigureNotifications(notifications => categories.ForEach(category => notifications.AddCategory(category)));
        categories.ForEach(category => builder.AddNotificationView<GoldenNotificationView>(category));

        // Act
        var exception = Record.Exception(builder.Build);

        // Assert
        (exception is InvalidOperationException).ShouldBe(isRefused);
    }

    [Fact]
    public void AppleWatchHost_HasAsManyScenes()
    {
        // Arrange
        var swift = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "platforms", "watchOS", "Host", "NotificationViews.swift"));

        // Act
        var slots = Slot().Matches(swift).Select(match => (Name: match.Groups[1].Value, Index: match.Groups[2].Value)).ToList();
        var scenes = Scene().Matches(swift).Select(match => match.Groups[1].Value);

        // Assert
        slots.ShouldBe(Enumerable.Range(0, NotificationViews.MaximumCount).Select(index => ($"{index}", $"{index}")));
        scenes.ShouldBe(slots.Select(slot => slot.Name));
    }

    [Fact]
    public void PreviewsPage_PutsTheViewIntoTheNotification()
    {
        // Arrange
        using var page = new PreviewPage("watchos", "{ names: [], shown: [], get: () => '', connect() {}, onChange() {}, showNotificationViews(views) { this.shown = views; } }");
        var batches = GoldenFile.Parse(GoldenFile.Read("notification-view")).ToList();
        const string Shown = "window.watchiousSimulation.shown.map((view) => `${view.id} ${view.isInteractive} ${view.element.className}`).join('|')";

        // Act
        page.Apply(batches[0].Patches);
        var before = page.Evaluate(Shown);
        page.Apply(batches[1].Patches);
        page.Apply(batches[2].Patches);
        page.Apply(batches[3].Patches);
        var both = page.Evaluate(Shown);
        page.Apply(batches[4].Patches);
        var after = page.Evaluate(Shown);

        // Assert
        before.ShouldBeEmpty();
        both.ShouldBe("1 true notification-view|2 false notification-view");
        after.ShouldBe("2 false notification-view");
    }

    private static Task<TestWatch> StartAsync(Func<WatchiousApp> createApp)
    {
        return TestWatch.StartAsync(createApp, new TestWatchOptions { Platform = WatchPlatform.watchOS });
    }

    private static Task ShowAsync(TestWatch watch, int id, string category, string set)
    {
        return watch.Services.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(id, "Next set", $"Set {set} is up")
        {
            CategoryId = category,
            Data = new Dictionary<string, string> { ["set"] = set },
        });
    }

    private static WatchiousApp CreateApp()
    {
        return WatchiousApp.CreateBuilder()
            .UseWatchiousApp<DialogPage>()
            .ConfigureNotifications(notifications => notifications.AddCategory(Category).AddCategory("quiet").AddCategory("other"))
            .AddNotificationView<GoldenNotificationView>(Category, isInteractive: true)
            .AddNotificationView<GoldenNotificationView>("quiet")
            .Build();
    }

    [GeneratedRegex(@"enum NotificationSlot(\d+): NotificationSlot \{ static let index = (\d+) \}")]
    private static partial Regex Slot();

    [GeneratedRegex(@"scene\(NotificationSlot(\d+)\.self\)")]
    private static partial Regex Scene();
}
