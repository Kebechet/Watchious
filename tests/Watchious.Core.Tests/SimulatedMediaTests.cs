using Shouldly;
using Watchious.Media;
using Xunit;

namespace Watchious.Core.Tests;

// The preview's and live mode's silent player, whose items take three minutes each.
public sealed class SimulatedMediaTests : IDisposable
{
    private readonly ManualClock _clock = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly FakeSimulatedWatch _watch;
    private readonly MediaPlayer _player;
    private int _ends;

    public SimulatedMediaTests()
    {
        _watch = new FakeSimulatedWatch { Clock = _clock };
        var logger = _logs.CreateLogger("Media");
        _player = new MediaPlayer(new SimulatedMedia(_watch, logger), TestWatchEvents.Unguarded, _clock, logger);
        _player.MediaEnded += OnEnded;
        _player.SetQueue([
            new MediaItem(MediaSource.FromUri("https://example.com/one.mp3")) { Title = "One" },
            new MediaItem(MediaSource.FromUri("https://example.com/two.mp3")),
        ]);
    }

    public void Dispose()
    {
        _player.MediaEnded -= OnEnded;
        _player.Dispose();
        _logs.Dispose();
    }

    [Fact]
    public void Play_WritesWhatAWatchWouldPlay()
    {
        // Act
        _player.Play();
        _player.Play();

        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.Playing);
        _player.Duration.ShouldBe(TimeSpan.FromMinutes(3));
        _logs.Entries.Select(entry => entry.Message).ShouldBe(["Plays \"One\""]);
    }

    [Fact]
    public void Items_PlayOneAfterTheOther_AndThenItEnds()
    {
        // Arrange
        _player.Play();

        // Act
        Pass(TimeSpan.FromMinutes(3));
        var second = (_player.CurrentIndex, _player.CurrentState, _player.Position);
        Pass(TimeSpan.FromMinutes(3));

        // Assert
        second.ShouldBe((1, MediaPlayerState.Playing, TimeSpan.Zero));
        _logs.Entries[^1].Message.ShouldBe("Plays https://example.com/two.mp3");
        _ends.ShouldBe(1);
        _player.CurrentState.ShouldBe(MediaPlayerState.Stopped);
        _player.CurrentIndex.ShouldBe(0);
        _watch.IsTicking.ShouldBeFalse();
    }

    [Fact]
    public void Play_AfterTheEnd_BeginsWithTheFirstItem()
    {
        // Arrange
        _player.Play();
        _player.SkipToNext();
        Pass(TimeSpan.FromMinutes(3));

        // Act
        _player.Play();
        Pass(TimeSpan.FromSeconds(10));

        // Assert
        _player.CurrentIndex.ShouldBe(0);
        _player.Position.ShouldBe(TimeSpan.FromSeconds(10));
        _logs.Entries.Select(entry => entry.Message).ShouldBe(["Plays \"One\"", "Plays https://example.com/two.mp3", "Plays \"One\""]);
    }

    [Fact]
    public void ALoop_NeverEnds()
    {
        // Arrange
        _player.ShouldLoopPlayback = true;
        _player.Play();

        // Act
        Pass(TimeSpan.FromMinutes(3));
        Pass(TimeSpan.FromMinutes(3));

        // Assert
        _ends.ShouldBe(0);
        _player.CurrentIndex.ShouldBe(0);
        _player.CurrentState.ShouldBe(MediaPlayerState.Playing);
    }

    [Fact]
    public void TwiceTheSpeed_TakesHalfTheTime()
    {
        // Arrange
        _player.Play();
        Pass(TimeSpan.FromMinutes(1));

        // Act
        _player.Speed = 2;
        Pass(TimeSpan.FromSeconds(59));
        var before = _player.CurrentIndex;
        Pass(TimeSpan.FromSeconds(1));

        // Assert
        before.ShouldBe(0);
        _player.CurrentIndex.ShouldBe(1);
    }

    [Fact]
    public void Pause_StaysWhereItIs_UntilPlay()
    {
        // Arrange
        _player.Play();
        Pass(TimeSpan.FromSeconds(10));

        // Act
        _player.Pause();
        Pass(TimeSpan.FromSeconds(10));
        var paused = (_player.CurrentState, _player.Position, _watch.IsTicking);
        _player.Play();
        Pass(TimeSpan.FromSeconds(10));

        // Assert
        paused.ShouldBe((MediaPlayerState.Paused, TimeSpan.FromSeconds(10), false));
        _player.Position.ShouldBe(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public void Stop_GoesBackToTheItemsBeginning()
    {
        // Arrange
        _player.Play();
        _player.SkipToNext();
        Pass(TimeSpan.FromSeconds(10));

        // Act
        _player.Stop();

        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.Stopped);
        _player.CurrentIndex.ShouldBe(1);
        _player.Position.ShouldBe(TimeSpan.Zero);
        _watch.IsTicking.ShouldBeFalse();
    }

    [Fact]
    public void SeekTo_BeyondTheEnd_EndsTheItem()
    {
        // Arrange
        _player.Play();

        // Act
        _player.SeekTo(TimeSpan.FromMinutes(10));
        _watch.Tick();

        // Assert
        _player.CurrentIndex.ShouldBe(1);
        _player.CurrentState.ShouldBe(MediaPlayerState.Playing);
    }

    [Fact]
    public void SeekTo_BeyondTheEnd_WhilePaused_WaitsAtTheEnd()
    {
        // Arrange
        _player.Play();
        _player.Pause();

        // Act
        _player.SeekTo(TimeSpan.FromMinutes(10));

        // Assert
        _player.Position.ShouldBe(TimeSpan.FromMinutes(3));
        _player.CurrentIndex.ShouldBe(0);
    }

    [Fact]
    public void ANewQueue_EndsTheOldOne()
    {
        // Arrange
        _player.Play();

        // Act
        _player.SetQueue([new MediaItem(MediaSource.FromUri("https://example.com/three.mp3"))]);

        // Assert
        _player.CurrentState.ShouldBe(MediaPlayerState.Stopped);
        _watch.IsTicking.ShouldBeFalse();
    }

    private void OnEnded(object? sender, EventArgs e)
    {
        _ends++;
    }

    private void Pass(TimeSpan time)
    {
        _clock.Advance(time);
        _watch.Tick();
    }
}
