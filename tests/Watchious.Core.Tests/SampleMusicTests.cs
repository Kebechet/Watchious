using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Media;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The sample's music page, with the preview's player.
public sealed class SampleMusicTests
{
    private readonly ManualClock _clock = new();
    private readonly RecordingLoggerProvider _log = new();
    private readonly FakeSimulatedWatch _simulatedWatch;

    public SampleMusicTests()
    {
        _simulatedWatch = new FakeSimulatedWatch { Clock = _clock };
    }

    [Fact]
    public async Task Buttons_TurnThePlayer_AndThePageShowsWhatItDoes()
    {
        // Arrange
        await using var watch = await StartAsync();
        await watch.WaitForAsync<Label>("Stopped", cancellationToken: TestContext.Current.CancellationToken);

        // Act, Assert
        await watch.Find<IconButton>("Play").TapAsync();
        await watch.WaitForAsync<Label>("0:00 of 3:00", cancellationToken: TestContext.Current.CancellationToken);
        _clock.Advance(TimeSpan.FromSeconds(1));
        await watch.WaitForAsync<Label>("0:01 of 3:00", cancellationToken: TestContext.Current.CancellationToken);

        await watch.Find<IconButton>("Next").TapAsync();
        await watch.WaitForAsync<Label>("Evening walk", cancellationToken: TestContext.Current.CancellationToken);

        await watch.Find<IconButton>("Pause").TapAsync();
        await watch.WaitForAsync<Label>("Paused", cancellationToken: TestContext.Current.CancellationToken);
        await watch.WaitForAsync<IconButton>("Play", cancellationToken: TestContext.Current.CancellationToken);

        await watch.Find<IconButton>("Previous").TapAsync();
        await watch.WaitForAsync<Label>("Morning walk", cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task SayTheTitle_SpeaksOverTheMusic()
    {
        // Arrange
        await using var watch = await StartAsync();
        await watch.Find<IconButton>("Play").TapAsync();
        await watch.WaitForAsync<Label>("0:00 of 3:00", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        await watch.Find<Button>("Say the title").TapAsync();

        // Assert
        await _log.WaitForAsync(entry => entry.Message == "Says \"Morning walk, by Watchious\"");
        await watch.WaitForAsync<Label>("0:00 of 3:00", cancellationToken: TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Music_GoesOn_WhenItsPageIsLeft()
    {
        // Arrange
        await using var watch = await StartAsync();
        await watch.Find<IconButton>("Play").TapAsync();
        await watch.WaitForAsync<Label>("0:00 of 3:00", cancellationToken: TestContext.Current.CancellationToken);
        var media = watch.Services.GetRequiredService<IMediaPlayer>();

        // Act
        await watch.OpenRouteAsync("/memo");
        _clock.Advance(TimeSpan.FromSeconds(30));
        var state = media.CurrentState;
        // Nobody shows the position any more.
        var timer = _clock.NextTimer;
        await watch.OpenRouteAsync("/music");

        // Assert
        state.ShouldBe(MediaPlayerState.Playing);
        timer.ShouldBeNull();
        await watch.WaitForAsync<Label>("0:30 of 3:00", cancellationToken: TestContext.Current.CancellationToken);
        media.Queue.Count.ShouldBe(2);
    }

    [Fact]
    public async Task Toggles_ChangeThePlayer()
    {
        // Arrange
        await using var watch = await StartAsync();
        var media = watch.Services.GetRequiredService<IMediaPlayer>();

        // Act
        await watch.Find<Toggle>("10 seconds").TapAsync();
        await watch.Find<Toggle>("Repeat").TapAsync();

        // Assert
        media.SkipInterval.ShouldBe(TimeSpan.FromSeconds(10));
        media.ShouldLoopPlayback.ShouldBeTrue();
    }

    [Fact]
    public async Task NowPlaying_IsOnAnAppleWatchOnly()
    {
        // Arrange
        await using var appleWatch = await StartAsync(WatchPlatform.watchOS);
        await using var wearWatch = await StartAsync(WatchPlatform.WearOS);

        // Act
        await appleWatch.Find<NavigationLink>("Now Playing").TapAsync();
        await wearWatch.OpenRouteAsync("/now-playing");

        // Assert
        await appleWatch.WaitForAsync<Apple.NowPlayingView>(cancellationToken: TestContext.Current.CancellationToken);
        wearWatch.FindAll<NavigationLink>("Now Playing").ShouldBeEmpty();
        await wearWatch.WaitForAsync<Label>("Only an Apple Watch has this view.", cancellationToken: TestContext.Current.CancellationToken);
    }

    private Task<TestWatch> StartAsync(WatchPlatform platform = WatchPlatform.WearOS)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Platform = platform,
            Route = "/music",
            ConfigureServices = services =>
            {
                services.AddSingleton<TimeProvider>(_clock);
                services.AddSingleton<ISimulatedWatch>(_simulatedWatch);
                services.AddSingleton<ILoggerProvider>(_log);
            },
        });
    }
}
