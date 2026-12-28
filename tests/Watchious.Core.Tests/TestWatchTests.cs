using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Essentials;
using Watchious.Hosting;
using Watchious.Samples.Counter;
using Xunit;

namespace Watchious.Core.Tests;

// The package Kebechet.Watchious.Testing on the Counter sample, as an app's own tests use it.
public class TestWatchTests
{
    [Fact]
    public async Task Tap_OnTheCounterButton_Counts()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp);

        // Act
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        watch.Find<Label>("Count: 1").IsShown.ShouldBeTrue();
        watch.FindAll<Label>("Count: 0").ShouldBeEmpty();
        watch.Route.ShouldBe("/");
    }

    [Fact]
    public async Task Tap_OnAToggle_SwitchesIt()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp);
        var warmUp = watch.Find<Toggle>("Warm-up");

        // Act
        await warmUp.TapAsync();

        // Assert
        warmUp.IsOn.ShouldBeTrue();
        await warmUp.TapAsync();
        warmUp.IsOn.ShouldBeFalse();
    }

    [Fact]
    public async Task Language_IsTheOptionsOne()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Language = "sk" });

        // Act
        await watch.Find<Button>("+1").TapAsync();

        // Assert
        watch.Find<Label>("Počet: 1").Text.ShouldBe("Počet: 1");
    }

    [Fact]
    public async Task Find_WithoutSuchAControl_SaysWhatIsThere()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/run" });

        // Act
        var exception = Should.Throw<ControlNotFoundException>(() => watch.Find<Button>("Stop"));

        // Assert
        exception.Message.ReplaceLineEndings("\n").ShouldBe("""
            The screen has no Button "Stop". The page /run shows:
            VStack
              Label "Ready"
              Label "Go back as you like."
              Button "Start"

            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task Find_WithSeveralOfThem_Throws()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/run" });

        // Act
        var exception = Should.Throw<ControlNotFoundException>(() => watch.Find<Label>());

        // Assert
        exception.Message.ShouldStartWith("The screen has 2 of these: Label. FindAll finds them all.");
        watch.FindAll<Label>().Select(label => label.Text).ShouldBe(["Ready", "Go back as you like."]);
    }

    [Fact]
    public async Task Find_ForAControlOfOneWatch_FindsIt()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/gauges" });

        // Act
        var timeText = watch.Find<Wear.TimeText>();

        // Assert
        timeText.Type.ShouldBe("Wear.TimeText");
    }

    [Fact]
    public async Task Find_ForAComponentOfTheApp_Throws()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/errors" });

        // Act
        var exception = Should.Throw<ArgumentException>(() => watch.Find<Samples.Counter.FailingButton>());

        // Assert
        exception.Message.ShouldContain("FailingButton is no control");
    }

    [Fact]
    public async Task Find_WithinAControl_LooksOnlyThere()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/settings" });
        var workout = watch.Find<Section>("Workout");

        // Act
        var rows = workout.FindAll<LabeledContent>();

        // Assert
        rows.Select(row => row.Text).ShouldBe(["Distance", "Average heart rate"]);
        rows[0].GetAttribute("Value").ShouldBe("5.2 km");
        watch.FindAll<LabeledContent>().Count.ShouldBe(3);
    }

    [Fact]
    public async Task Tap_OnADisabledControl_Throws()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/settings" });
        var volume = watch.Find<NavigationLink>("Volume");
        await watch.Find<Toggle>("Sound").TapAsync();

        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => volume.TapAsync());

        // Assert
        exception.Message.ShouldBe("NavigationLink \"Volume\" is disabled.");
        volume.IsEnabled.ShouldBeFalse();
        watch.Route.ShouldBe("/settings");
    }

    [Fact]
    public async Task Tap_OnALink_OpensItsPage()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/settings" });
        var units = watch.Find<NavigationLink>("Units");

        // Act
        await units.TapAsync();

        // Assert
        watch.Route.ShouldBe("/setting/Units");
        units.IsShown.ShouldBeFalse();
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => units.TapAsync());
        exception.Message.ShouldBe("NavigationLink \"Units\" is no longer on the screen.");
        await watch.GoBackAsync();
        watch.Title.ShouldBe("Settings");
        units.IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task EnterText_IsWhatTheUserConfirmed()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/input" });
        var name = watch.Find<TextField>(automationId: "name");

        // Act
        await name.EnterTextAsync("A morning run around the lake");

        // Assert
        name.Text.ShouldBe("A morning run around");
        watch.Find<Section>("Saved A morning run around").Text.ShouldBe("Workout");
        await Should.ThrowAsync<InvalidOperationException>(() => watch.Find<TextField>("Serial number").EnterTextAsync("1"));
    }

    [Fact]
    public async Task Gestures_ReachTheClosestListener()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/gestures" });
        var distance = watch.Find<Label>("5 km");
        var last = watch.Find<Label>(automationId: "last");

        // Act
        await distance.TapAsync();
        var afterTap = last.Text;
        await distance.LongPressAsync();
        var afterLongPress = last.Text;
        await distance.SwipeAsync(SwipeDirection.Left);

        // Assert
        afterTap.ShouldBe("Tapped the run");
        afterLongPress.ShouldBe("Held the run");
        last.Text.ShouldBe("Swiped Left");
    }

    [Fact]
    public async Task Tap_OnADoubleTapListener_NeedsBothTaps()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/gestures" });
        var heart = watch.Find<Image>("Like");

        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => heart.TapAsync());
        await heart.TapAsync(2);

        // Assert
        exception.Message.ShouldBe("Image \"Like\" needs TapAsync(2).");
        heart.GetAttribute("TintColor").ShouldNotBeNull();
    }

    [Fact]
    public async Task SetValue_MovesASlider()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/sliders" });
        var volume = watch.Find<Slider>("Volume");

        // Act
        await volume.SetValueAsync(7);

        // Assert
        volume.Value.ShouldBe(7);
        watch.Find<Section>("Volume 7").IsShown.ShouldBeTrue();
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => volume.SetValueAsync(11));
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => volume.TapAsync());
        exception.Message.ShouldBe("A tap on Slider \"Volume\" does nothing in a test. Use SetValueAsync.");
    }

    [Fact]
    public async Task Tabs_ShowOneAtATime()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/tabs" });
        var tabs = watch.Find<TabView>();

        // Act
        var before = watch.FindAll<Button>("New lap").Count;
        await tabs.SwipeAsync(SwipeDirection.Up);
        await tabs.SelectAsync(2);
        await watch.Find<Button>("New lap").TapAsync();
        await tabs.SelectAsync(0);

        // Assert
        before.ShouldBe(0);
        watch.Find<Label>("9 laps").IsShown.ShouldBeTrue();
        await Should.ThrowAsync<ArgumentOutOfRangeException>(() => tabs.SwipeAsync(SwipeDirection.Down));
    }

    [Fact]
    public async Task Dialog_IsAllThereIs()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/dialogs" });
        var rename = watch.Find<Button>("Rename");

        // Act
        await rename.TapAsync();
        var isCovered = !rename.IsShown;
        await watch.Find<TextField>().EnterTextAsync("Evening run");
        await watch.Find<Button>("Save").TapAsync();

        // Assert
        isCovered.ShouldBeTrue();
        watch.FindAll<Label>().Select(label => label.Text).ShouldBe(["Evening run", "Renamed"]);
    }

    [Fact]
    public async Task GoBack_ClosesADialog()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/dialogs" });
        await watch.Find<Button>("Delete").TapAsync();
        var type = watch.Find("Delete this workout?").Type;

        // Act
        await watch.GoBackAsync();

        // Assert
        type.ShouldBe("Dialog");
        watch.Find<Label>("Kept").IsShown.ShouldBeTrue();
        watch.Route.ShouldBe("/dialogs");
    }

    [Fact]
    public async Task GoBack_FollowsThePage()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/run" });

        // Act
        await watch.Find<Button>("Start").TapAsync();
        var refused = await Should.ThrowAsync<InvalidOperationException>(watch.GoBackAsync);
        await watch.Find<Button>("End").TapAsync();
        await watch.GoBackAsync();
        var first = await Should.ThrowAsync<InvalidOperationException>(watch.GoBackAsync);

        // Assert
        refused.Message.ShouldBe("The page /run doesn't let the user go back (IPage.IsBackEnabled).");
        first.Message.ShouldBe("This is the app's first page: going back leaves the app.");
        watch.Route.ShouldBe("/");
    }

    [Fact]
    public async Task GoBack_FromAPageThatAsks_ShowsItsQuestion()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/note" });
        await watch.Find<Editor>().EnterTextAsync("Milk");

        // Act
        await watch.GoBackAsync();
        await watch.Find<Button>("Discard").TapAsync();

        // Assert
        await watch.WaitUntilAsync(() => watch.Route == "/", TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task WaitFor_FindsWhatComesLater()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/navigation" });

        // Act
        await watch.Find<Button>("Save and open").TapAsync();
        await watch.WaitUntilAsync(() => watch.Route == "/goals", TestContext.Current.CancellationToken);

        // Assert
        watch.Title.ShouldBe("Goals");
    }

    [Fact]
    public async Task WaitFor_InVain_SaysWhatIsThere()
    {
        // Arrange
        var options = new TestWatchOptions { Route = "/run", Timeout = TimeSpan.FromMilliseconds(200) };
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options);

        // Act
        var missing = await Should.ThrowAsync<TimeoutException>(
            () => watch.WaitForAsync<Label>("Running", cancellationToken: TestContext.Current.CancellationToken));
        var untrue = await Should.ThrowAsync<TimeoutException>(
            () => watch.WaitUntilAsync(() => watch.Title == "Run", TestContext.Current.CancellationToken));

        // Assert
        missing.Message.ShouldStartWith("The screen has no Label \"Running\". The page /run shows:");
        untrue.Message.ShouldStartWith("Waited 0.2 s in vain for () => watch.Title == \"Run\". The page /run shows:");
    }

    [Fact]
    public async Task AppError_FailsTheTest()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/errors" });

        // Act
        var exception = await Should.ThrowAsync<AppErrorException>(() => watch.Find<Button>("Throw").TapAsync());

        // Assert
        exception.Message.ShouldBe("The app threw an exception: The button threw.");
        exception.InnerException.ShouldBeOfType<InvalidOperationException>();
        Should.Throw<AppErrorException>(() => watch.Find<Button>("Throw"));
    }

    [Fact]
    public async Task AppError_ThatTheTestIsAbout_IsInErrors()
    {
        // Arrange
        var options = new TestWatchOptions { Route = "/errors", ThrowsAppErrors = false };
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options);

        // Act
        await watch.Find<Button>("Throw later").TapAsync();
        await watch.WaitUntilAsync(() => watch.Errors.Count > 0, TestContext.Current.CancellationToken);

        // Assert
        watch.Errors.Single().Message.ShouldBe("The button threw after a while.");
    }

    [Fact]
    public async Task Start_OfAnAppWithoutTheRoute_Throws()
    {
        // Act
        var exception = await Should.ThrowAsync<ArgumentException>(
            () => TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/nowhere" }));

        // Assert
        exception.Message.ShouldStartWith("The app has no page for /nowhere.");
    }

    [Fact]
    public async Task Haptics_AreRemembered()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/haptics" });

        // Act
        await watch.Find<Button>("Success").TapAsync();
        await watch.Find<Button>("Up").TapAsync();

        // Assert
        watch.Haptics.ShouldBe([HapticFeedback.Success, HapticFeedback.DirectionUp]);
    }

    [Fact]
    public async Task Device_TellsTheAppOfAChange()
    {
        // Arrange
        var options = new TestWatchOptions { Route = "/power", Device = new TestDevice { BatteryPercent = 80 } };
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options);
        var before = watch.Describe();

        // Act
        watch.Device.BatteryPercent = 15;

        // Assert
        await watch.WaitUntilAsync(() => watch.Describe().Contains("15"), TestContext.Current.CancellationToken);
        before.ShouldContain("80");
        Should.Throw<ArgumentOutOfRangeException>(() => watch.Device.BatteryPercent = 101);
    }

    [Fact]
    public async Task Device_OfAnotherWatch_IsRefused()
    {
        // Arrange
        var options = new TestWatchOptions();
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options);

        // Act & Assert
        await Should.ThrowAsync<InvalidOperationException>(() => TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options));
    }

    [Fact]
    public async Task Platform_IsTheOptionsOne()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(
            CounterApp.CreateWatchiousApp, new TestWatchOptions { Platform = WatchPlatform.watchOS, Route = "/haptics" });

        // Act
        var buttons = watch.FindAll<Button>("Vibrate 1 s");

        // Assert
        buttons.ShouldBeEmpty();
        watch.Services.GetRequiredService<IDeviceInfo>().Platform.ShouldBe(WatchPlatform.watchOS);
    }

    [Fact]
    public async Task Storage_IsEachWatchsOwn()
    {
        // Arrange
        await using var first = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp);
        await using var second = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp);
        var file = Path.Combine(first.Services.GetRequiredService<IFileSystem>().AppDataDirectory, "note.txt");

        // Act
        first.Services.GetRequiredService<IPreferences>().Set("testwatch", "first");
        await File.WriteAllTextAsync(file, "first", TestContext.Current.CancellationToken);

        // Assert
        second.Services.GetRequiredService<IPreferences>().ContainsKey("testwatch").ShouldBeFalse();
        Directory.GetFiles(second.Services.GetRequiredService<IFileSystem>().AppDataDirectory).ShouldBeEmpty();
        await first.DisposeAsync();
        File.Exists(file).ShouldBeFalse();
    }

    [Fact]
    public async Task HeartRate_FollowsTheTestsClock()
    {
        // Arrange
        var clock = new ManualClock();
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = "/heart-rate",
            Device = new TestDevice { HeartRate = 150 },
            ConfigureServices = services => services.AddSingleton<TimeProvider>(clock),
        });

        // Act
        await watch.Find<Button>("Allow").TapAsync();
        clock.Advance(TimeSpan.FromMinutes(5));

        // Assert
        await watch.WaitUntilAsync(() => watch.Describe().Contains("150"), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ScrollTo_ARowOfAVirtualize_FindsItAndLoadsMoreOnTheWay()
    {
        // Arrange
        var history = CreateHistory(100);
        history.OnLoadMore = async () =>
        {
            await Task.Yield();
            history.Walks.AddRange(Enumerable.Range(history.Walks.Count + 1, 50).Select(HistoryState.CreateWalk));
        };
        await using var watch = await StartHistoryAsync(history);
        var before = watch.FindAll<Label>("Walk 237").Count;

        // Act
        var row = await watch.ScrollToAsync<Label>("Walk 237", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        before.ShouldBe(0);
        row.IsShown.ShouldBeTrue();
        history.Walks.Count.ShouldBe(250);
        await watch.ScrollToAsync<Label>("Walk 1", cancellationToken: TestContext.Current.CancellationToken);
        row.IsShown.ShouldBeFalse();
    }

    [Fact]
    public async Task ScrollTo_ARowThatIsntThere_SaysWhatIsAtTheEnd()
    {
        // Arrange
        await using var watch = await StartHistoryAsync(CreateHistory(33));

        // Act
        var exception = await Should.ThrowAsync<ControlNotFoundException>(
            () => watch.ScrollToAsync<Label>("Walk 34", cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        exception.Message.ShouldContain("""
              Virtualize (rows 16 to 33 of 33)
                Label "Walk 16"
            """.ReplaceLineEndings("\n"));
        exception.Message.ShouldContain("Label \"Walk 33\"");
    }

    [Fact]
    public async Task Find_AVirtualize_HasItsFirstRows()
    {
        // Arrange
        await using var watch = await StartHistoryAsync(CreateHistory(33));

        // Act
        var rows = watch.Find<Virtualize<Walk>>().FindAll<Label>();

        // Assert
        rows[0].Text.ShouldBe("Walk 1");
        rows.Count.ShouldBe(10);
    }

    // Longer than the test waits for the app after each step.
    [Fact]
    public async Task ScrollTo_ARowThatTakesLongToLoad_WaitsForIt()
    {
        // Arrange
        var history = CreateHistory(20);
        history.OnLoadMore = async () =>
        {
            await Task.Delay(300);
            history.Walks.AddRange(Enumerable.Range(history.Walks.Count + 1, 20).Select(HistoryState.CreateWalk));
        };
        await using var watch = await StartHistoryAsync(history);

        // Act
        var row = await watch.ScrollToAsync<Label>("Walk 55", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        row.IsShown.ShouldBeTrue();
        history.LoadCount.ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task ScrollTo_ARowWhoseLoadingFailsLater_Throws()
    {
        // Arrange
        var history = CreateHistory(20);
        history.OnLoadMore = async () =>
        {
            await Task.Delay(300);
            throw new InvalidOperationException("No network.");
        };
        await using var watch = await StartHistoryAsync(history);

        // Act
        var exception = await Should.ThrowAsync<AppErrorException>(
            () => watch.ScrollToAsync<Label>("Walk 55", cancellationToken: TestContext.Current.CancellationToken));

        // Assert
        exception.Message.ShouldContain("No network.");
        watch.Errors.Count.ShouldBe(1);
    }

    // A list that never ends.
    [Theory]
    [InlineData(10)]
    [InlineData(200)]
    public async Task ScrollTo_ARowOfAnEndlessList_GivesUp(int loadMilliseconds)
    {
        // Arrange
        var history = CreateHistory(50);
        history.OnLoadMore = async () =>
        {
            await Task.Delay(loadMilliseconds);
            history.Walks.AddRange(Enumerable.Range(history.Walks.Count + 1, 50).Select(HistoryState.CreateWalk));
        };
        await using var watch = await StartHistoryAsync(history, TimeSpan.FromMilliseconds(300));

        // Act & Assert
        await Should.ThrowAsync<TimeoutException>(() => watch.ScrollToAsync<Label>("Run", cancellationToken: TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task ScrollTo_AControlThatIsThere_FindsItWithoutScrolling()
    {
        // Arrange
        var history = CreateHistory(8);
        await using var watch = await StartHistoryAsync(history);

        // Act
        var row = await watch.ScrollToAsync("Walk 8", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        row.Text.ShouldBe("Walk 8");
        history.LoadCount.ShouldBe(0);
    }

    [Fact]
    public async Task ConfigureServices_ReplacesTheAppsOwn()
    {
        // Arrange
        var script = new LifecycleScript();

        // Act
        await using var watch = await TestWatch.StartAsync(CreateLifecycleApp, new TestWatchOptions
        {
            ConfigureServices = services => services.AddSingleton(script),
        });

        // Assert
        script.Calls.ShouldContain("root initialized");
    }

    [Fact]
    public async Task Notification_IsShownAndOpensItsPage()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CreateReminderApp);

        // Act
        await watch.Find<Button>("Remind").TapAsync();
        var notification = watch.Notifications.Single();
        await notification.TapAsync();

        // Assert
        notification.Notification.Title.ShouldBe("Charge the watch");
        watch.Route.ShouldBe("/charger");
        watch.Notifications.ShouldBeEmpty();
        await Should.ThrowAsync<InvalidOperationException>(notification.TapAsync);
    }

    [Fact]
    public async Task Phone_AnswersAndAsks()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions { Route = "/phone" });
        watch.Phone.Answer = question => new Dictionary<string, string> { ["answer"] = $"You asked {question.Count} thing" };

        // Act
        await watch.Find<Button>("Ask the phone").TapAsync();
        await watch.WaitUntilAsync(() => watch.Describe().Contains("You asked 1 thing"), TestContext.Current.CancellationToken);
        watch.Phone.Send(PhoneMessageKind.Message, new Dictionary<string, string> { ["text"] = "Dinner is ready" });

        // Assert
        await watch.WaitUntilAsync(() => watch.Describe().Contains("Dinner is ready"), TestContext.Current.CancellationToken);
        watch.Phone.Received.ShouldContain(message => message.Kind == PhoneMessageKind.Question);
    }

    [Fact]
    public async Task Phone_OutOfReach_GetsNothing()
    {
        // Arrange
        var options = new TestWatchOptions { Route = "/phone", Device = new TestDevice { IsPhoneInReach = false } };
        await using var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, options);

        // Act
        await watch.Find<Button>("Send hello").TapAsync();

        // Assert
        watch.Find<Label>("Phone not reachable").IsShown.ShouldBeTrue();
        watch.Phone.Received.ShouldNotContain(message => message.Kind == PhoneMessageKind.Message);
    }

    [Fact]
    public async Task Dispose_EndsTheAppsPages()
    {
        // Arrange
        var watch = await TestWatch.StartAsync(CreateLifecycleApp);
        var script = watch.Services.GetRequiredService<LifecycleScript>();

        // Act
        await watch.DisposeAsync();

        // Assert
        script.Calls[^1].ShouldBe("root disposed");
    }

    [Fact]
    public async Task Dispose_StopsRemembering()
    {
        // Arrange
        var watch = await TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            // One that outlives the app, whose haptics are logged too.
            ConfigureServices = services => services.AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance),
        });
        var haptics = watch.Services.GetRequiredService<IHaptics>();
        var phone = watch.Services.GetRequiredService<ISimulatedPhone>();

        // Act
        await watch.DisposeAsync();
        haptics.Play(HapticFeedback.Success);
        phone.Receive(PhoneDelivery.Message, "{}");

        // Assert
        watch.Haptics.ShouldBeEmpty();
        watch.Phone.Received.ShouldBeEmpty();
    }

    private static WatchiousApp CreateLifecycleApp()
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<LifecyclePage>();
        builder.Services.AddSingleton<LifecycleScript>();
        return builder.Build();
    }

    private static HistoryState CreateHistory(int count)
    {
        return new HistoryState { Walks = [.. Enumerable.Range(1, count).Select(HistoryState.CreateWalk)] };
    }

    private static Task<TestWatch> StartHistoryAsync(HistoryState history, TimeSpan? timeout = null)
    {
        return TestWatch.StartAsync(
            () => WatchiousApp.CreateBuilder().UseWatchiousApp<VirtualizePage>().Build(),
            new TestWatchOptions
            {
                Timeout = timeout ?? TimeSpan.FromSeconds(10),
                ConfigureServices = services => services.AddSingleton(history),
            });
    }

    private static WatchiousApp CreateReminderApp()
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<ReminderPage>();
        builder.AddRoute<DatePage>("/charger");
        return builder.Build();
    }
}
