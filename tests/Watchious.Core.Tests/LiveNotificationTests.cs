using System.Text;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// The app's notifications on the watch that a live host runs on.
public sealed class LiveNotificationTests : IDisposable
{
    private readonly ManualClock _clock = new();
    private readonly LiveWatch _live = new(["Notifications", "Permissions.PostNotifications", "android.permission.POST_NOTIFICATIONS"]);
    private readonly List<JsonElement> _calls = [];
    private readonly List<string> _onPage = [];
    private readonly List<PreviewWatch> _watches = [];
    private readonly List<ServiceProvider> _providers = [];
    private readonly NotificationSchedule _schedule = PreviewWatch.NewSchedule();
    private bool _isAllowed = true;
    private int _answer = 1;

    public LiveNotificationTests()
    {
        _live.Called += OnCalled;
    }

    public void Dispose()
    {
        _live.Called -= OnCalled;
        _watches.ForEach(watch => watch.PageMessage -= OnPageMessage);
        foreach (var provider in _providers)
        {
            provider.Dispose();
        }
    }

    [Fact]
    public async Task Notification_GoesToTheWatch_NotToThePage()
    {
        // Arrange
        var notifications = Create(PreviewPlatform.WearOS).GetRequiredService<ILocalNotifications>();
        var picture = Path.GetTempFileName();
        await File.WriteAllBytesAsync(picture, [1, 2, 3], TestContext.Current.CancellationToken);

        // Act
        await notifications.ShowAsync(new LocalNotification(7, "Drink", "One glass")
        {
            Subtitle = "Water",
            ImagePath = picture,
            Group = "drinks",
            ChannelId = "quiet",
            CategoryId = "reminder",
            Route = "/water",
            Data = new Dictionary<string, string> { ["glass"] = "1" },
            DismissalId = "phone-7",
        });

        // Assert
        _onPage.ShouldBeEmpty();
        Shown().ShouldHaveSingleItem().ShouldBe(
            """{"id":7,"title":"Drink","subtitle":"Water","body":"One glass","picture":"AQID","messages":null,"group":"drinks","channel":"quiet","route":"/water","data":{"glass":"1"},"dismissalId":"phone-7","actions":[{"id":"later","title":"Later","opensApp":false,"placeholder":null,"replies":[]},{"id":"open","title":"Open","opensApp":true,"placeholder":null,"replies":[]},{"id":"answer","title":"Answer","opensApp":false,"placeholder":"Answer","replies":["A glass"]}],"delay":0,"repeat":"None","interval":0}""");
    }

    // What the app draws goes to the watch, and the live host has no notification to put a view into.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Notification_HasNoViewOfTheApp(bool isSimulated)
    {
        // Arrange
        var services = Create(PreviewPlatform.watchOS);
        var watch = _watches.Single();
        watch.Settings = watch.Settings with { IsSimulated = isSimulated };

        // Act
        await services.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(7, "Drink") { CategoryId = "reminder" });

        // Assert
        _onPage.Count.ShouldBe(isSimulated ? 1 : 0);
        services.GetRequiredService<NotificationViews>().Shown.ShouldBeEmpty();
    }

    [Fact]
    public async Task Chat_ComesWithItsMessages()
    {
        // Arrange
        var notifications = Create(PreviewPlatform.WearOS).GetRequiredService<ILocalNotifications>();
        var message = new NotificationMessage("Coach", "See you at 6", DateTimeOffset.FromUnixTimeMilliseconds(1_800_000_000_123));

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "Coach") { Messages = [message] });

        // Assert
        Shown().ShouldHaveSingleItem().ShouldContain("""
            "messages":[{"sender":"Coach","text":"See you at 6","time":1800000000123}]
            """);
    }

    [Fact]
    public async Task AppleWatch_GetsWhatItsHostReads_AndThePicture()
    {
        // Arrange
        var notifications = Create(PreviewPlatform.watchOS).GetRequiredService<ILocalNotifications>();
        var picture = Path.ChangeExtension(Path.GetTempFileName(), ".png");
        await File.WriteAllBytesAsync(picture, [1, 2, 3], TestContext.Current.CancellationToken);
        var monday = new DateTimeOffset(_clock.GetUtcNow().Date.AddDays(((int)DayOfWeek.Monday - (int)_clock.GetUtcNow().DayOfWeek + 7) % 7 + 7), TimeSpan.Zero);
        var time = new DateTimeOffset(monday.Date.AddHours(7).AddMinutes(30), _clock.LocalTimeZone.GetUtcOffset(monday.Date.AddHours(7)));

        // Act
        await notifications.ShowAsync(new LocalNotification(3, "Weigh in", NotifyTime: time)
        {
            Repeat = NotificationRepeat.Weekly,
            ChannelId = "quiet",
            CategoryId = "reminder",
            ImagePath = picture,
            Route = "/weight",
        });

        // Assert
        var arguments = Calls("notifications.show").ShouldHaveSingleItem();
        arguments.GetProperty("picture").GetString().ShouldBe("AQID");
        arguments.GetProperty("pictureExtension").GetString().ShouldBe("png");
        var notification = arguments.GetProperty("notification");
        notification.GetProperty("id").GetInt32().ShouldBe(3);
        notification.GetProperty("title").GetString().ShouldBe("Weigh in");
        notification.GetProperty("imagePath").ValueKind.ShouldBe(JsonValueKind.Null);
        notification.GetProperty("route").GetString().ShouldBe("/weight");
        notification.GetProperty("categoryId").GetString().ShouldBe("reminder");
        notification.GetProperty("level").GetInt32().ShouldBe((int)NotificationInterruptionLevel.Passive);
        notification.GetProperty("weekday").GetInt32().ShouldBe(2);
        notification.GetProperty("hour").GetInt32().ShouldBe(7);
        notification.GetProperty("minute").GetInt32().ShouldBe(30);
        notification.GetProperty("second").GetInt32().ShouldBe(0);
        notification.GetProperty("interval").ValueKind.ShouldBe(JsonValueKind.Null);
    }

    [Fact]
    public async Task ScheduledNotification_IsKeptByTheWatch_AndNeverShownByTheComputer()
    {
        // Arrange
        var notifications = Create(PreviewPlatform.WearOS).GetRequiredService<ILocalNotifications>();

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "Once", NotifyTime: _clock.GetUtcNow().AddSeconds(30)));
        await notifications.ShowAsync(new LocalNotification(2, "Often") { Repeat = NotificationRepeat.Interval, RepeatInterval = TimeSpan.FromMinutes(1) });
        _clock.Advance(TimeSpan.FromMinutes(1));
        var waiting = await notifications.GetPendingAsync();

        // Assert
        var shown = Calls("notifications.show");
        shown.Select(call => call.GetProperty("delay").GetInt64()).ShouldBe([30_000, 60_000]);
        shown.Select(call => call.GetProperty("repeat").GetString()).ShouldBe(["None", "Interval"]);
        shown.Select(call => call.GetProperty("interval").GetInt64()).ShouldBe([0, 60_000]);
        waiting.ShouldHaveSingleItem().Id.ShouldBe(2);
        _onPage.ShouldBeEmpty();
    }

    [Fact]
    public async Task NewRun_GivesTheWatch_WhatStillWaits()
    {
        // Arrange
        var first = Create(PreviewPlatform.WearOS);
        await first.GetRequiredService<ILocalNotifications>().ShowAsync(new LocalNotification(1, "Later", NotifyTime: _clock.GetUtcNow().AddMinutes(10)));
        await first.DisposeAsync();
        _calls.Clear();
        _clock.Advance(TimeSpan.FromMinutes(4));

        // Act
        Create(PreviewPlatform.WearOS);

        // Assert
        Names().ShouldBe(["notifications.start", "notifications.show"]);
        var start = Calls("notifications.start").Single();
        start.GetProperty("channels").GetRawText().ShouldBe(
            """[{"id":"quiet","name":"Quiet ones","description":"No hurry","isPassive":true,"isSilent":true}]""");
        start.GetProperty("categories")[0].GetProperty("actions")[2].GetProperty("textInput").GetProperty("suggestedReplies")[0].GetString().ShouldBe("A glass");
        Calls("notifications.show").Single().GetProperty("delay").GetInt64().ShouldBe(360_000);
    }

    [Fact]
    public async Task Cancel_TakesItFromTheWatch()
    {
        // Arrange
        var notifications = Create(PreviewPlatform.WearOS).GetRequiredService<ILocalNotifications>();
        await notifications.ShowAsync(new LocalNotification(1, "Later", NotifyTime: _clock.GetUtcNow().AddMinutes(10)));
        _calls.Clear();

        // Act
        notifications.Cancel(1);
        notifications.CancelAll();

        // Assert
        Names().ShouldBe(["notifications.cancel", "notifications.cancelAll"]);
        _calls[0].GetProperty("arguments").GetRawText().ShouldBe("""{"id":1}""");
        (await notifications.GetPendingAsync()).ShouldBeEmpty();
    }

    [Fact]
    public async Task PagesSwitch_MovesWhatWaits_ToThePageAndBack()
    {
        // Arrange
        var provider = Create(PreviewPlatform.WearOS);
        var watch = provider.GetRequiredService<PreviewWatch>();
        var notifications = provider.GetRequiredService<ILocalNotifications>();
        await notifications.ShowAsync(new LocalNotification(1, "Soon", NotifyTime: _clock.GetUtcNow().AddMinutes(1)));
        await notifications.ShowAsync(new LocalNotification(2, "Late", NotifyTime: _clock.GetUtcNow().AddMinutes(9)));
        _calls.Clear();

        // Act
        watch.Settings = watch.Settings with { IsSimulated = true };
        var whileSimulated = Names();
        _clock.Advance(TimeSpan.FromMinutes(1));
        _calls.Clear();
        watch.Settings = watch.Settings with { IsSimulated = false };

        // Assert
        whileSimulated.ShouldBe(["notifications.start"]);
        _onPage.ShouldHaveSingleItem().ShouldContain("Soon");
        Names().ShouldBe(["notifications.start", "notifications.show"]);
        Calls("notifications.show").Single().GetProperty("id").GetInt32().ShouldBe(2);
    }

    [Fact]
    public async Task Answer_OnTheWatch_ReachesTheApp_AlsoOneOfAnEarlierRun()
    {
        // Arrange
        var notifications = Create(PreviewPlatform.WearOS).GetRequiredService<ILocalNotifications>();
        var tapped = new TaskCompletionSource<NotificationTappedEventArgs>();
        var invoked = new TaskCompletionSource<NotificationActionEventArgs>();
        notifications.NotificationTapped += (_, e) => tapped.TrySetResult(e);
        notifications.ActionInvoked += (_, e) => invoked.TrySetResult(e);

        // Act
        Say("""{"notificationResponse": {"id": 5, "actionId": null, "text": null, "data": null}}""");
        Say("""{"notificationResponse": {"id": 7, "actionId": "answer", "text": "A glass", "data": {"glass": "1"}}}""");
        var tap = await tapped.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        var action = await invoked.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        // Assert
        tap.Id.ShouldBe(5);
        tap.Data.ShouldBeEmpty();
        action.Id.ShouldBe(7);
        action.ActionId.ShouldBe("answer");
        action.Text.ShouldBe("A glass");
        action.Data["glass"].ShouldBe("1");
    }

    [Theory]
    [InlineData(nameof(PreviewPlatform.WearOS))]
    [InlineData(nameof(PreviewPlatform.watchOS))]
    public async Task Notification_NeedsTheUsersPermission_OnTheWatch(string platform)
    {
        // Arrange
        _isAllowed = false;
        var notifications = Create(Enum.Parse<PreviewPlatform>(platform)).GetRequiredService<ILocalNotifications>();

        // Act
        var show = () => notifications.ShowAsync(new LocalNotification(1, "Drink"));

        // Assert
        await show.ShouldThrowAsync<PermissionException>();
        Names().ShouldContain("permissions.request");
        Shown().ShouldBeEmpty();
    }

    [Fact]
    public async Task Notification_ThatTheWatchRefuses_Fails()
    {
        // Arrange
        _answer = 0;
        var notifications = Create(PreviewPlatform.watchOS).GetRequiredService<ILocalNotifications>();

        // Act
        var show = () => notifications.ShowAsync(new LocalNotification(1, "Drink"));

        // Assert
        await show.ShouldThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task LiveHost_ThatShowsNone_LeavesThemToThePage()
    {
        // Arrange
        var older = new LiveWatch(["Accelerometer"]);
        older.Called += OnCalled;
        var notifications = Create(PreviewPlatform.WearOS, older).GetRequiredService<ILocalNotifications>();

        // Act
        await notifications.ShowAsync(new LocalNotification(1, "Drink"));
        older.Called -= OnCalled;

        // Assert
        _calls.ShouldBeEmpty();
        _onPage.ShouldHaveSingleItem().ShouldContain("Drink");
    }

    [Fact]
    public async Task EndedRun_LeavesTheWatchAlone()
    {
        // Arrange
        var provider = Create(PreviewPlatform.WearOS);
        var watch = provider.GetRequiredService<PreviewWatch>();
        var count = 0;
        provider.GetRequiredService<ILocalNotifications>().NotificationTapped += (_, _) => count++;
        await provider.DisposeAsync();
        _calls.Clear();

        // Act
        watch.Settings = watch.Settings with { IsSimulated = true };
        Say("""{"notificationResponse": {"id": 5}}""");
        await Task.Delay(100, TestContext.Current.CancellationToken);

        // Assert
        _calls.ShouldBeEmpty();
        count.ShouldBe(0);
    }

    private ServiceProvider Create(PreviewPlatform platform, LiveWatch? live = null)
    {
        var watch = new PreviewWatch(platform) { Live = live ?? _live, Device = new PreviewDevice { IsVirtual = true }, NotificationSchedule = _schedule };
        watch.PageMessage += OnPageMessage;
        _watches.Add(watch);
        var options = new NotificationOptions()
            .AddChannel(new NotificationChannel("quiet", "Quiet ones") { Description = "No hurry", Level = NotificationInterruptionLevel.Passive, IsSilent = true })
            .AddCategory(
                "reminder",
                new NotificationAction("later", "Later"),
                new NotificationAction("open", "Open") { OpensApp = true },
                new NotificationAction("answer", "Answer") { TextInput = new NotificationTextInput(null, "A glass") });
        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        services.AddSingleton(options);
        services.AddSingleton(new NotificationViews([new NotificationViewSettings("reminder", true)]));
        services.AddSingleton(watch);
        services.AddSingleton(provider => new NotificationResponses(provider, TestWatchEvents.Unguarded, (_, exception) => throw exception));
        PreviewEssentials.AddTo(services, watch);
        services.AddLogging(logging => logging.ClearProviders());
        var provider = services.BuildServiceProvider();
        _providers.Add(provider);
        // As AppRun does for every run.
        _ = provider.GetRequiredService<PreviewLocalNotifications>();
        return provider;
    }

    private void OnCalled(byte[] json)
    {
        var call = JsonDocument.Parse(json).RootElement;
        _calls.Add(call);
        if (!call.TryGetProperty("id", out var id))
        {
            return;
        }

        var arguments = call.GetProperty("arguments");
        var permission = new { status = _isAllowed ? "Granted" : "Denied", isAskedAgain = false };
        var permissions = new Dictionary<string, object> { ["android.permission.POST_NOTIFICATIONS"] = permission };
        var result = call.GetProperty("call").GetString() == "notifications.show" ? $"{_answer}"
            : arguments.TryGetProperty("permission", out _) ? (_isAllowed ? "2" : "1")
            : JsonSerializer.Serialize(new { isLocationOn = true, permissions });
        Say($$"""{"answer": {{id}}, "result": {{result}}}""");
    }

    private void OnPageMessage(byte[] json)
    {
        _onPage.Add(Encoding.UTF8.GetString(json));
    }

    private void Say(string json)
    {
        _live.Receive(JsonDocument.Parse(json).RootElement);
    }

    private string[] Names()
    {
        return [.. _calls.Select(call => call.GetProperty("call").GetString()!)];
    }

    private JsonElement[] Calls(string api)
    {
        return [.. _calls.Where(call => call.GetProperty("call").GetString() == api).Select(call => call.GetProperty("arguments"))];
    }

    private string[] Shown()
    {
        return [.. Calls("notifications.show").Select(arguments => arguments.GetRawText())];
    }
}
