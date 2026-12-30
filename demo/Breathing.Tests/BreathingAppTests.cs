using System.Reflection;
using Microsoft.Extensions.DependencyInjection;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Health;
using Watchious.Testing;
using Xunit;

namespace Breathing.Tests;

public sealed class BreathingAppTests
{
    // Calm breathes in for 5 s.
    private const string Session = "/session/calm/3";

    [Fact]
    public async Task FinishedSession_UpdatesTheTotalsOnTheList()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);
        watch.Find<Label>("No sessions yet");

        // Act
        watch.Services.GetRequiredService<BreathingSettings>().AddFinishedSession(TimeSpan.FromSeconds(50));

        // Assert
        await watch.WaitForAsync<Label>("1 session · 50 s", cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task List_StopsFollowingTheTotals_WhenTheAppEnds()
    {
        // Arrange
        var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);
        var settings = watch.Services.GetRequiredService<BreathingSettings>();
        Assert.True(HasSubscribers(settings, nameof(BreathingSettings.Changed)));

        // Act
        await watch.DisposeAsync();
        settings.AddFinishedSession(TimeSpan.FromSeconds(50));

        // Assert
        Assert.False(HasSubscribers(settings, nameof(BreathingSettings.Changed)));
        Assert.Empty(watch.Errors);
    }

    [Fact]
    public async Task Session_StartsFromTheList()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);

        // Act
        await StartSessionAsync(watch);

        // Assert
        watch.Find<Label>("Breathe in");
        Assert.Contains(HapticFeedback.Start, watch.Haptics);
        Assert.True(watch.Services.GetRequiredService<BreathingSettings>().HasAskedForHeartRate);
    }

    [Fact]
    public async Task Session_CountsItsSecondsDown()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, new TestWatchOptions { Route = Session });
        watch.Find<Label>("5");

        // Act and assert
        await watch.WaitForAsync<Label>("4", cancellationToken: TestContext.Current.CancellationToken);
        await watch.WaitForAsync<Label>("3", cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Session_KeepsTheScreenOnUntilTheUserLeaves()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, new TestWatchOptions { Route = Session });
        var display = watch.Services.GetRequiredService<IDeviceDisplay>();
        await watch.WaitUntilAsync(() => display.KeepScreenOn, cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.Find<Button>("End").TapAsync();

        // Assert
        await watch.WaitUntilAsync(() => !display.KeepScreenOn, cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Session_WaitsWhileTheAppIsAway_AndGoesOnWhenItIsBack()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, new TestWatchOptions { Route = Session });
        var display = watch.Services.GetRequiredService<IDeviceDisplay>();
        await watch.WaitUntilAsync(() => display.KeepScreenOn, cancellationToken: TestContext.Current.CancellationToken);

        // Act and assert: away, the session stops counting and lets the screen go.
        watch.Device.AppState = AppState.Background;
        await watch.WaitUntilAsync(() => !display.KeepScreenOn, cancellationToken: TestContext.Current.CancellationToken);
        var secondsLeft = SecondsLeft(watch);
        await Task.Delay(TimeSpan.FromSeconds(1.5), TestContext.Current.CancellationToken);
        Assert.Equal(secondsLeft, SecondsLeft(watch));

        // Back, it keeps the screen on again and goes on.
        watch.Device.AppState = AppState.Active;
        await watch.WaitUntilAsync(() => SecondsLeft(watch) < secondsLeft, cancellationToken: TestContext.Current.CancellationToken);
        Assert.True(display.KeepScreenOn);
    }

    [Theory]
    [InlineData(WatchPlatform.WearOS)]
    [InlineData(WatchPlatform.watchOS)]
    public async Task Session_ShowsTheHeartRate(WatchPlatform platform)
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, new TestWatchOptions { Platform = platform });
        watch.Device.HeartRate = 62;

        // Act
        await StartSessionAsync(watch);

        // Assert
        await watch.WaitForAsync<Label>("Breath 1 of 3 · 62 bpm", cancellationToken: TestContext.Current.CancellationToken);
    }

    [Theory]
    [InlineData(WatchPlatform.WearOS)]
    [InlineData(WatchPlatform.watchOS)]
    public async Task Session_RunsWithoutTheHeartRate_WhenTheUserRefuses(WatchPlatform platform)
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp, new TestWatchOptions { Platform = platform });
        watch.Device.PermissionAnswer = PermissionStatus.Denied;

        // Act
        await StartSessionAsync(watch);
        await watch.WaitUntilAsync(() => SecondsLeft(watch) < 5, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find<Label>("Breath 1 of 3");
        Assert.True(watch.Services.GetRequiredService<IDeviceDisplay>().KeepScreenOn);
        Assert.Empty(watch.Errors);
    }

    [Fact]
    public async Task Session_IsAWorkoutOnAnAppleWatch_UntilTheUserLeaves()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(
            WatchiousProgram.CreateWatchiousApp, new TestWatchOptions { Platform = WatchPlatform.watchOS });
        var health = watch.Services.GetRequiredService<IHealthService>();

        // Act
        await StartSessionAsync(watch);
        var isRunningDuringSession = await health.Activity.IsRunning();
        var keepsScreenOn = watch.Services.GetRequiredService<IDeviceDisplay>().KeepScreenOn;
        await watch.Find<Button>("End").TapAsync();
        await watch.Services.GetRequiredService<SessionWatch>().StopAsync();
        var isRunningAfterwards = await health.Activity.IsRunning();

        // Assert
        Assert.True(isRunningDuringSession);
        Assert.False(keepsScreenOn);
        Assert.False(isRunningAfterwards);
        Assert.False(health.HeartRate.IsMonitoring);
    }

    [Fact]
    public async Task Start_AsksForTheHeartRate_BeforeTheFirstSessionOnly()
    {
        // Arrange: a watch where the user would allow it now, but the app has asked before.
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);
        watch.Services.GetRequiredService<BreathingSettings>().HasAskedForHeartRate = true;
        var health = watch.Services.GetRequiredService<IHealthService>();

        // Act
        await StartSessionAsync(watch);
        await watch.WaitUntilAsync(() => SecondsLeft(watch) < 5, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find<Label>("Breath 1 of 3");
        Assert.False(health.HeartRate.IsMonitoring);
    }

    [Fact]
    public async Task Session_StopsListening_WhenTheUserLeaves()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);
        await StartSessionAsync(watch);
        var sessionWatch = watch.Services.GetRequiredService<SessionWatch>();
        Assert.True(HasSubscribers(sessionWatch, nameof(SessionWatch.HeartRateChanged)));

        // Act
        await watch.GoBackAsync();
        watch.Device.AppState = AppState.Background;
        watch.Device.AppState = AppState.Active;

        // Assert
        Assert.False(HasSubscribers(sessionWatch, nameof(SessionWatch.HeartRateChanged)));
        Assert.False(watch.Services.GetRequiredService<IDeviceDisplay>().KeepScreenOn);
        Assert.Empty(watch.Errors);
    }

    [Fact]
    public async Task SessionWatch_IgnoresHeartRates_AfterASession()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(WatchiousProgram.CreateWatchiousApp);
        await StartSessionAsync(watch);
        await watch.Find<Button>("End").TapAsync();
        var sessionWatch = watch.Services.GetRequiredService<SessionWatch>();
        await sessionWatch.StopAsync();
        var heartRates = watch.Services.GetRequiredService<IHealthService>().HeartRate;
        var received = new TaskCompletionSource();
        void OnHeartRateReceived(object? sender, HeartRateReading reading) => received.TrySetResult();

        // Act: somebody else in the app measures it.
        heartRates.HeartRateReceived += OnHeartRateReceived;
        await heartRates.Start();
        await received.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        await heartRates.Stop();
        heartRates.HeartRateReceived -= OnHeartRateReceived;

        // Assert
        Assert.Null(sessionWatch.HeartRate);
    }

    private static async Task StartSessionAsync(TestWatch watch)
    {
        await watch.Find<Button>("Calm").TapAsync();
        await watch.Find<Picker>("Breaths").SelectAsync("3");
        await watch.Find<Button>("Start · 0:30").TapAsync();
        await watch.WaitForAsync<Button>("End", cancellationToken: TestContext.Current.CancellationToken);
    }

    private static int SecondsLeft(TestWatch watch)
    {
        return watch.FindAll<Label>().Select(label => int.TryParse(label.Text, out var seconds) ? seconds : 0).Max();
    }

    // The compiler keeps an event's handlers in a private field of its name.
    private static bool HasSubscribers(object publisher, string eventName)
    {
        var field = publisher.GetType().GetField(eventName, BindingFlags.Instance | BindingFlags.NonPublic)!;
        return field.GetValue(publisher) is not null;
    }
}
