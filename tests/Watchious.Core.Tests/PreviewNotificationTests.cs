using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The app's notifications on the preview's page.
public class PreviewNotificationTests
{
    private readonly ManualClock _clock = new();
    private readonly List<string> _sent = [];
    private readonly List<string> _handled = [];

    [Fact]
    public async Task Notification_ForNow_ShowsOnThePageAtOnce()
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.watchOS));

        // Act
        await app.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(1, "Drink", "One glass") { CategoryId = "reminder" });

        // Assert
        var notification = JsonDocument.Parse(_sent.ShouldHaveSingleItem()).RootElement.GetProperty("notification");
        notification.GetProperty("title").GetString().ShouldBe("Drink");
        notification.GetProperty("body").GetString().ShouldBe("One glass");
        var actions = notification.GetProperty("actions").EnumerateArray().ToList();
        actions.Select(action => action.GetProperty("title").GetString()).ShouldBe(["Later", "Open", "Answer"]);
        actions[0].GetProperty("placeholder").ValueKind.ShouldBe(JsonValueKind.Null);
        actions[2].GetProperty("placeholder").GetString().ShouldBe("How much?");
        actions[2].GetProperty("replies").EnumerateArray().Select(reply => reply.GetString()).ShouldBe(["A glass"]);
    }

    [Fact]
    public async Task Notification_WithAChat_ShowsItOnlyOnWearOS()
    {
        // Arrange
        var chat = new LocalNotification(1, "Coach", "See you at 6") { Messages = [new NotificationMessage("Coach", "Hello", default), new NotificationMessage("Coach", "See you at 6", default)] };
        await using var wearOS = CreateApp(new PreviewWatch(PreviewPlatform.WearOS));
        await using var watchOS = CreateApp(new PreviewWatch(PreviewPlatform.watchOS));

        // Act
        await wearOS.GetRequiredService<ILocalNotifications>().ShowAsync(chat);
        await watchOS.GetRequiredService<ILocalNotifications>().ShowAsync(chat);

        // Assert
        _sent.Select(json => JsonDocument.Parse(json).RootElement.GetProperty("notification").GetProperty("body").GetString())
            .ShouldBe(["Coach: Hello\nCoach: See you at 6", "See you at 6"]);
    }

    [Fact]
    public async Task Notification_WithATime_ComesThen_AndAgainWhenItRepeats()
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.WearOS));
        var notifications = app.GetRequiredService<ILocalNotifications>();

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "Once", NotifyTime: _clock.GetUtcNow().AddSeconds(90)));
        await notifications.ShowAsync(new LocalNotification(2, "Often") { Repeat = NotificationRepeat.Interval, RepeatInterval = TimeSpan.FromMinutes(1) });
        var before = Titles();
        _clock.Advance(TimeSpan.FromMinutes(1));
        var afterOne = Titles();
        _clock.Advance(TimeSpan.FromSeconds(30));
        _clock.Advance(TimeSpan.FromSeconds(30));
        var pending = await notifications.GetPendingAsync();

        // Assert
        before.ShouldBeEmpty();
        afterOne.ShouldBe(["Often"]);
        Titles().ShouldBe(["Often", "Once", "Often"]);
        pending.ShouldHaveSingleItem().NotifyTime.ShouldBe(_clock.Start.AddMinutes(3));
    }

    [Fact]
    public async Task Notification_ThatWaits_ComesInTheNextRunOfTheApp()
    {
        // Arrange
        var schedule = PreviewWatch.NewSchedule();
        var first = CreateApp(new PreviewWatch(PreviewPlatform.WearOS) { NotificationSchedule = schedule });
        await first.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(1, "Later", NotifyTime: _clock.GetUtcNow().AddDays(40)));
        await first.DisposeAsync();

        // Act
        await using var second = CreateApp(new PreviewWatch(PreviewPlatform.WearOS) { NotificationSchedule = schedule });
        second.GetRequiredService<PreviewLocalNotifications>();
        for (var day = 0; day < 40; day++)
        {
            _clock.Advance(TimeSpan.FromDays(1));
        }

        // Assert
        Titles().ShouldBe(["Later"]);
    }

    [Fact]
    public async Task Notification_WhenTheUserRefuses_Throws()
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.WearOS) { Settings = new() { PermissionAnswer = PermissionStatus.Denied } });

        // Act
        var show = () => app.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(1, "Drink"));

        // Assert
        await show.ShouldThrowAsync<PermissionException>();
        _sent.ShouldBeEmpty();
    }

    [Fact]
    public async Task Cancelled_ItLeavesThePageAndTheSchedule()
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.WearOS));
        var notifications = app.GetRequiredService<ILocalNotifications>();
        await notifications.ShowAsync(new LocalNotification(1, "Now"));
        await notifications.ShowAsync(new LocalNotification(2, "Soon", NotifyTime: _clock.GetUtcNow().AddMinutes(1)));

        // Act
        notifications.Cancel(1);
        notifications.CancelAll();
        _clock.Advance(TimeSpan.FromMinutes(1));

        // Assert
        _sent.Count.ShouldBe(2);
        _sent[1].ShouldBe("""{"goneNotification":1}""");
    }

    [Theory]
    [InlineData(null, "/drinks", "tap 1 glass=2")]
    [InlineData("open", "/drinks", "open 1  glass=2")]
    [InlineData("answer", null, "answer 1 three glass=2")]
    public async Task Answer_ReachesTheAppsHandler_AndOpensThePageOnlyWithTheApp(string? actionId, string? route, string expected)
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.WearOS));
        var notifications = app.GetRequiredService<PreviewLocalNotifications>();
        await notifications.ShowAsync(new LocalNotification(1, "Drink")
        {
            CategoryId = "reminder",
            Route = "/drinks",
            Data = new Dictionary<string, string> { ["glass"] = "2" },
        });
        var handler = (Handler)app.GetRequiredService<INotificationHandler>();

        // Act
        var opened = notifications.Answer(new PreviewNotificationAnswer(1, actionId, actionId == "answer" ? "three" : null, IsDismissed: false));
        var openedAgain = notifications.Answer(new PreviewNotificationAnswer(1, actionId, null, IsDismissed: false));
        await handler.Called.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Assert
        opened.ShouldBe(route);
        openedAgain.ShouldBeNull();
        _handled.ShouldBe([expected]);
    }

    [Fact]
    public async Task Dismissed_TheAppHearsNothing()
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.WearOS));
        var notifications = app.GetRequiredService<PreviewLocalNotifications>();
        await notifications.ShowAsync(new LocalNotification(1, "Drink") { Route = "/drinks" });

        // Act
        var opened = notifications.Answer(new PreviewNotificationAnswer(1, null, null, IsDismissed: true));
        notifications.ShowAgain();

        // Assert
        opened.ShouldBeNull();
        Titles().ShouldBe(["Drink"]);
        _handled.ShouldBeEmpty();
    }

    [Fact]
    public async Task Picture_ReachesThePageInTheMessage_AndAMissingOneIsLeftOut()
    {
        // Arrange
        await using var app = CreateApp(new PreviewWatch(PreviewPlatform.WearOS));
        var notifications = app.GetRequiredService<ILocalNotifications>();
        var picture = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "images", "watchos", "golden_photo@2x.png");

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "With") { ImagePath = picture });
        await notifications.ShowAsync(new LocalNotification(2, "Without") { ImagePath = picture + ".gone" });

        // Assert
        var images = _sent.Select(json => JsonDocument.Parse(json).RootElement.GetProperty("notification").GetProperty("image").GetString()).ToList();
        images[0].ShouldBe("data:;base64," + Convert.ToBase64String(await File.ReadAllBytesAsync(picture, TestContext.Current.CancellationToken)));
        images[1].ShouldBeNull();
    }

    private IEnumerable<string> Titles()
    {
        return [.. _sent.Select(json => JsonDocument.Parse(json).RootElement)
            .Where(message => message.TryGetProperty("notification", out _))
            .Select(message => message.GetProperty("notification").GetProperty("title").GetString()!)];
    }

    private ServiceProvider CreateApp(PreviewWatch watch)
    {
        watch.PageMessage += OnPageMessage;
        var options = new NotificationOptions().AddCategory(
            "reminder",
            new NotificationAction("later", "Later"),
            new NotificationAction("open", "Open") { OpensApp = true },
            new NotificationAction("answer", "Answer") { TextInput = new NotificationTextInput("How much?", "A glass") });
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(options);
        services.AddSingleton(new NotificationViews([]));
        services.AddSingleton(provider => new NotificationResponses(provider, TestWatchEvents.Unguarded, (_, exception) => throw exception));
        services.AddSingleton<INotificationHandler>(new Handler(_handled));
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging => logging.ClearProviders());
        return services.BuildServiceProvider();
    }

    private void OnPageMessage(byte[] json)
    {
        _sent.Add(Encoding.UTF8.GetString(json));
    }

    private sealed class Handler(List<string> handled) : INotificationHandler
    {
        private readonly TaskCompletionSource _called = new();

        public Task Called => _called.Task;

        public Task OnTappedAsync(NotificationTappedEventArgs notification)
        {
            return Add($"tap {notification.Id} {Describe(notification.Data)}");
        }

        public Task OnActionAsync(NotificationActionEventArgs action)
        {
            return Add($"{action.ActionId} {action.Id} {action.Text} {Describe(action.Data)}");
        }

        private Task Add(string call)
        {
            handled.Add(call);
            _called.TrySetResult();
            return Task.CompletedTask;
        }

        private static string Describe(IReadOnlyDictionary<string, string> data)
        {
            return string.Join(',', data.Select(value => $"{value.Key}={value.Value}"));
        }
    }
}
