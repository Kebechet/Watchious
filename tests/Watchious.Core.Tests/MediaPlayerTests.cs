using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Media;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class MediaPlayerTests : IDisposable
{
    private static readonly MediaItem[] Songs = [CreateItem("One"), CreateItem("Two"), CreateItem("Three")];

    private readonly FakeMediaBackend _backend = new();
    private readonly ManualClock _clock = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly List<string> _events = [];
    private readonly MediaPlayer _player;

    public MediaPlayerTests()
    {
        _player = new MediaPlayer(_backend, TestWatchEvents.Unguarded, _clock, _logs.CreateLogger("Media"));
    }

    public void Dispose()
    {
        _player.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public void NewPlayer_HasNothing()
    {
        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.None);
        _player.Queue.ShouldBeEmpty();
        _player.CurrentIndex.ShouldBe(-1);
        _player.CurrentItem.ShouldBeNull();
        _player.Position.ShouldBe(TimeSpan.Zero);
        _player.Duration.ShouldBeNull();
        _player.Speed.ShouldBe(1);
        _player.SkipInterval.ShouldBeNull();
        _player.ShouldLoopPlayback.ShouldBeFalse();
    }

    [Fact]
    public void SetQueue_WaitsStoppedAtTheItem()
    {
        // Arrange
        Listen();

        // Act
        _player.SetQueue(Songs, startIndex: 1, TimeSpan.FromSeconds(10));

        // Assert
        _backend.Calls.ShouldBe(["queue of 3 at 1, 10 s"]);
        _player.CurrentState.ShouldBe(MediaPlayerState.Stopped);
        _player.Queue.ShouldBe(Songs);
        _player.CurrentIndex.ShouldBe(1);
        _player.CurrentItem.ShouldBe(Songs[1]);
        _player.Position.ShouldBe(TimeSpan.FromSeconds(10));
        _events.ShouldBe(["item Two", "state Stopped", "position 10"]);
    }

    [Fact]
    public void SetQueue_KeepsItsOwnListOfTheItems()
    {
        // Arrange
        List<MediaItem> items = [.. Songs];
        _player.SetQueue(items);

        // Act
        items.Clear();

        // Assert
        _player.Queue.Count.ShouldBe(3);
    }

    [Fact]
    public void SetQueue_WithoutItems_HasNothingAgain()
    {
        // Arrange
        _player.SetQueue(Songs);

        // Act
        _player.SetQueue([]);

        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.None);
        _player.CurrentIndex.ShouldBe(-1);
        _player.CurrentItem.ShouldBeNull();
        _backend.Calls[^1].ShouldBe("queue of 0 at 0, 0 s");
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(-1, 0)]
    [InlineData(0, -1)]
    public void SetQueue_AtAPlaceThatIsntThere_Throws_AndKeepsTheOldOne(int index, int seconds)
    {
        // Arrange
        _player.SetQueue([Songs[2]]);

        // Act
        var set = () => _player.SetQueue(Songs, index, TimeSpan.FromSeconds(seconds));

        // Assert
        set.ShouldThrow<ArgumentOutOfRangeException>();
        _player.Queue.ShouldBe([Songs[2]]);
        _backend.Calls.Count.ShouldBe(1);
    }

    [Fact]
    public void Play_WithoutAQueue_SaysWhatIsMissing()
    {
        // Act
        var play = _player.Play;

        // Assert
        play.ShouldThrow<InvalidOperationException>().Message.ShouldContain("SetQueue");
        _backend.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void State_IsWhatTheWatchSays_NotWhatTheAppAskedFor()
    {
        // Arrange
        _player.SetQueue(Songs);

        // Act
        _player.Play();
        var asked = _player.CurrentState;
        _backend.Tell(MediaPlayerState.Opening, duration: null);
        var opening = _player.CurrentState;
        _backend.Tell(MediaPlayerState.Playing);

        // Assert
        _backend.Calls[^1].ShouldBe("play");
        asked.ShouldBe(MediaPlayerState.Stopped);
        opening.ShouldBe(MediaPlayerState.Opening);
        _player.CurrentState.ShouldBe(MediaPlayerState.Playing);
        _player.Duration.ShouldBe(TimeSpan.FromMinutes(3));
    }

    [Fact]
    public void Position_CountsOnWhileItPlays_AtItsSpeed()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, seconds: 5);

        // Act
        _clock.Advance(TimeSpan.FromSeconds(10));
        var atOnce = _player.Position;
        _player.Speed = 1.5;
        var atTheNewSpeed = _player.Position;
        _clock.Advance(TimeSpan.FromSeconds(10));
        var faster = _player.Position;
        _backend.Tell(MediaPlayerState.Paused, seconds: 31);
        _clock.Advance(TimeSpan.FromSeconds(10));

        // Assert
        atOnce.ShouldBe(TimeSpan.FromSeconds(15));
        atTheNewSpeed.ShouldBe(TimeSpan.FromSeconds(15));
        faster.ShouldBe(TimeSpan.FromSeconds(30));
        _player.Position.ShouldBe(TimeSpan.FromSeconds(31));
    }

    [Fact]
    public void Position_StaysWithinTheItem()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, seconds: 175);

        // Act
        _clock.Advance(TimeSpan.FromSeconds(10));

        // Assert
        _player.Position.ShouldBe(TimeSpan.FromMinutes(3));
    }

    [Fact]
    public void Position_OfAStreamWithoutAnEnd_GoesOn()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, duration: null);

        // Act
        _clock.Advance(TimeSpan.FromHours(1));

        // Assert
        _player.Position.ShouldBe(TimeSpan.FromHours(1));
        _player.Duration.ShouldBeNull();
    }

    [Fact]
    public void PositionChanged_ComesEachSecond_OnlyWhileItPlays()
    {
        // Arrange
        _player.SetQueue(Songs);
        _player.PositionChanged += OnPositionChanged;

        // Act
        Pass(seconds: 2);
        var stopped = Take();
        _backend.Tell(MediaPlayerState.Playing);
        Pass(seconds: 3);
        var playing = Take();
        _backend.Tell(MediaPlayerState.Paused, seconds: 3);
        Pass(seconds: 2);
        var paused = Take();
        _player.PositionChanged -= OnPositionChanged;
        _backend.Tell(MediaPlayerState.Playing, seconds: 3);
        Pass(seconds: 2);

        // Assert
        stopped.ShouldBeEmpty();
        playing.ShouldBe(["position 0", "position 1", "position 2", "position 3"]);
        paused.ShouldBe(["position 3"]);
        _events.ShouldBeEmpty();
    }

    [Fact]
    public void PositionChanged_WithoutASubscriber_WakesTheWatchForNothing()
    {
        // Arrange
        _player.SetQueue(Songs);

        // Act
        _backend.Tell(MediaPlayerState.Playing);
        var alone = _clock.NextTimer;
        _player.PositionChanged += OnPositionChanged;
        var shown = _clock.NextTimer;
        _player.PositionChanged -= OnPositionChanged;

        // Assert
        alone.ShouldBeNull();
        shown.ShouldBe(TimeSpan.FromSeconds(1));
        _clock.NextTimer.ShouldBeNull();
    }

    [Fact]
    public void SkipToNext_TwiceBeforeTheWatchAnswers_GoesTwoItemsOn()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, seconds: 20);
        Listen();

        // Act
        _player.SkipToNext();
        _player.SkipToNext();
        _player.SkipToNext();

        // Assert
        _backend.Calls[1..].ShouldBe(["seek 1, 0 s", "seek 2, 0 s"]);
        _player.CurrentItem.ShouldBe(Songs[2]);
        _player.Duration.ShouldBeNull();
        _events.ShouldBe(["item Two", "position 0", "item Three", "position 0"]);
    }

    [Fact]
    public void Jump_DropsWhatTheWatchToldBefore()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, seconds: 20);
        var before = _backend.Request;
        Listen();

        // Act
        _player.SkipToNext();
        _backend.Tell(MediaPlayerState.Playing, index: 0, seconds: 21, request: before);
        _backend.Listener.OnEnded(before);
        _backend.Tell(MediaPlayerState.Opening, index: 1);

        // Assert
        _events.ShouldBe(["item Two", "position 0", "state Opening", "position 0"]);
    }

    [Fact]
    public void SkipToNext_InALoop_BeginsAgain()
    {
        // Arrange
        _player.SetQueue(Songs, startIndex: 2);
        _player.ShouldLoopPlayback = true;

        // Act
        _player.SkipToNext();

        // Assert
        _player.CurrentIndex.ShouldBe(0);
        _backend.Calls[^1].ShouldBe("seek 0, 0 s");
    }

    [Theory]
    [InlineData(1, 3, false, "seek 0, 0 s")]
    [InlineData(1, 3.1, false, "seek 1, 0 s")]
    [InlineData(0, 1, false, "seek 0, 0 s")]
    [InlineData(0, 1, true, "seek 2, 0 s")]
    public void SkipToPrevious_GoesToTheBeginningFirst(int index, double seconds, bool isLooping, string expected)
    {
        // Arrange
        _player.SetQueue(Songs, index);
        _player.ShouldLoopPlayback = isLooping;
        _backend.Tell(MediaPlayerState.Playing, index);
        _clock.Advance(TimeSpan.FromSeconds(seconds));

        // Act
        _player.SkipToPrevious();

        // Assert
        _backend.Calls[^1].ShouldBe(expected);
        _player.Position.ShouldBe(TimeSpan.Zero);
    }

    [Fact]
    public void SeekTo_IsShownAtOnce_AndNeverBeforeTheBeginning()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Paused, seconds: 20);

        // Act
        _player.SeekTo(TimeSpan.FromSeconds(50));
        var there = _player.Position;
        _player.SeekTo(TimeSpan.FromSeconds(-10));

        // Assert
        there.ShouldBe(TimeSpan.FromSeconds(50));
        _player.Position.ShouldBe(TimeSpan.Zero);
        _player.Duration.ShouldBe(TimeSpan.FromMinutes(3));
        _backend.Calls[1..].ShouldBe(["seek 0, 50 s", "seek 0, 0 s"]);
    }

    [Fact]
    public void Jumps_WithoutAQueue_DoNothing()
    {
        // Act
        _player.SeekTo(TimeSpan.FromSeconds(5));
        _player.SkipToNext();
        _player.SkipToPrevious();
        _player.ShouldLoopPlayback = true;
        _player.SkipToNext();
        _player.SkipToPrevious();

        // Assert
        _backend.Calls.ShouldBeEmpty();
        _player.CurrentIndex.ShouldBe(-1);
    }

    [Fact]
    public void NewsOfAnEarlierQueue_AreIgnored()
    {
        // Arrange
        _player.SetQueue(Songs);
        var earlier = _backend.Request;
        _player.SetQueue([Songs[0]]);
        Listen();

        // Act
        _backend.Tell(MediaPlayerState.Playing, index: 2, request: earlier);
        _backend.Listener.OnEnded(earlier);
        _backend.Listener.OnFailed(earlier, "Gone.");
        _backend.Listener.OnRefused(earlier, "Gone.");

        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.Stopped);
        _player.CurrentIndex.ShouldBe(0);
        _events.ShouldBeEmpty();
        _logs.Entries.ShouldBeEmpty();
    }

    [Fact]
    public void End_StopsAtTheBeginning_BeforeItIsTold()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, index: 2, seconds: 180);
        Listen();
        var atTheEnd = MediaPlayerState.None;
        _player.MediaEnded += (_, _) => atTheEnd = _player.CurrentState;

        // Act
        _backend.Listener.OnEnded(_backend.Request);

        // Assert
        _events.ShouldBe(["item One", "state Stopped", "position 0", "ended"]);
        atTheEnd.ShouldBe(MediaPlayerState.Stopped);
    }

    [Fact]
    public void Failure_KeepsThePlace_AndSaysWhy()
    {
        // Arrange
        _player.SetQueue(Songs);
        _backend.Tell(MediaPlayerState.Playing, index: 1, seconds: 20);
        _clock.Advance(TimeSpan.FromSeconds(5));
        Listen();

        // Act
        _backend.Listener.OnFailed(_backend.Request, "No network.");

        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.Failed);
        _player.CurrentItem.ShouldBe(Songs[1]);
        _player.Position.ShouldBe(TimeSpan.FromSeconds(25));
        _events.ShouldBe(["state Failed", "position 25", "failed: No network."]);
        _logs.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("Two") && entry.Message.Contains("No network."));
    }

    [Fact]
    public void Refusal_IsInTheLog()
    {
        // Arrange
        _player.SetQueue(Songs);

        // Act
        _backend.Listener.OnRefused(_backend.Request, "The watch has no headphones.");

        // Assert
        _logs.Entries.ShouldContain(entry => entry.Level == LogLevel.Warning && entry.Message.Contains("The watch has no headphones."));
    }

    [Theory]
    [InlineData(1.5, 1.5)]
    [InlineData(0.1, 0.5)]
    [InlineData(5, 2)]
    public void Speed_StaysWithinItsLimits(double speed, double expected)
    {
        // Act
        _player.Speed = speed;

        // Assert
        _player.Speed.ShouldBe(expected);
        _backend.Settings.ShouldBe(new MediaSettings(expected, IsLooping: false, SkipInterval: null));
    }

    [Fact]
    public void Settings_ArePassedOnTogether()
    {
        // Act
        _player.Speed = 1.25;
        _player.ShouldLoopPlayback = true;
        _player.SkipInterval = TimeSpan.FromSeconds(30);

        // Assert
        _backend.Settings.ShouldBe(new MediaSettings(1.25, IsLooping: true, TimeSpan.FromSeconds(30)));
        _player.SkipInterval = null;
        _backend.Settings.ShouldBe(new MediaSettings(1.25, IsLooping: true, SkipInterval: null));
    }

    [Fact]
    public void SenselessSettings_Throw()
    {
        // Act
        var speed = () => { _player.Speed = double.NaN; };
        var interval = () => { _player.SkipInterval = TimeSpan.Zero; };

        // Assert
        speed.ShouldThrow<ArgumentOutOfRangeException>();
        interval.ShouldThrow<ArgumentOutOfRangeException>();
        _backend.Settings.ShouldBeNull();
    }

    [Fact]
    public void PauseAndStop_ReachTheWatch()
    {
        // Arrange
        _player.SetQueue(Songs);

        // Act
        _player.Pause();
        _player.Stop();

        // Assert
        _backend.Calls[1..].ShouldBe(["pause", "stop"]);
    }

    [Fact]
    public void Dispose_ReleasesTheWatchsPlayer_AndTicksNoMore()
    {
        // Arrange
        _player.SetQueue(Songs);
        _player.PositionChanged += OnPositionChanged;
        _backend.Tell(MediaPlayerState.Playing);
        _events.Clear();

        // Act
        _player.Dispose();
        Pass(seconds: 2);

        // Assert
        _backend.Calls[^1].ShouldBe("release");
        _events.ShouldBeEmpty();
        _player.PositionChanged -= OnPositionChanged;
    }

    [Fact]
    public void WithoutAWatch_PlaySaysSo()
    {
        // Arrange
        using var services = new ServiceCollection().AddLogging().AddSingleton(TestWatchEvents.Unguarded).AddMediaPlayer().BuildServiceProvider();
        var player = services.GetRequiredService<IMediaPlayer>();
        player.SetQueue(Songs);

        // Act
        var play = player.Play;

        // Assert
        play.ShouldThrow<FeatureNotSupportedException>();
        services.GetRequiredService<IMediaPlayer>().ShouldBeSameAs(player);
    }

    private static MediaItem CreateItem(string title)
    {
        return new MediaItem(MediaSource.FromUri($"https://example.com/{title}.mp3")) { Title = title };
    }

    // The player lives no longer than its test.
    private void Listen()
    {
        _player.CurrentItemChanged += (_, _) => _events.Add($"item {_player.CurrentItem?.Title}");
        _player.StateChanged += (_, _) => _events.Add($"state {_player.CurrentState}");
        _player.PositionChanged += OnPositionChanged;
        _player.MediaEnded += (_, _) => _events.Add("ended");
        _player.MediaFailed += (_, e) => _events.Add($"failed: {e.ErrorMessage}");
    }

    private void OnPositionChanged(object? sender, EventArgs e)
    {
        _events.Add($"position {_player.Position.TotalSeconds}");
    }

    private void Pass(int seconds)
    {
        for (var i = 0; i < seconds; i++)
        {
            _clock.Advance(TimeSpan.FromSeconds(1));
        }
    }

    private List<string> Take()
    {
        List<string> events = [.. _events];
        _events.Clear();
        return events;
    }
}
