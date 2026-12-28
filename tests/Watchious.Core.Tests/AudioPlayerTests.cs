using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Watchious.Audio;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AudioPlayerTests
{
    private readonly FakeAudioBackend _backend = new();
    private readonly AudioManager _audio;

    public AudioPlayerTests()
    {
        _audio = new AudioManager(
            _backend, new FakePermissions(), new FolderFileSystem(Path.GetTempPath()), TestWatchEvents.Unguarded, NullLogger<AudioManager>.Instance);
    }

    private FakeTrack Track => _backend.Track!;

    [Fact]
    public void Player_OfAStream_ReadsItToItsEnd()
    {
        // Arrange
        var stream = new MemoryStream([1, 2, 3]);

        // Act
        using var player = _audio.CreatePlayer(stream);
        stream.Dispose();

        // Assert
        _backend.Content.Bytes.ShouldBe([1, 2, 3]);
        _backend.Content.FilePath.ShouldBeNull();
        player.Duration.ShouldBe(2);
        player.IsPlaying.ShouldBeFalse();
        player.Volume.ShouldBe(1);
        player.Speed.ShouldBe(1);
    }

    [Fact]
    public void Player_OfAnEmptyStream_Throws()
    {
        // Act
        var create = () => _audio.CreatePlayer(new MemoryStream());

        // Assert
        create.ShouldThrow<FailedToLoadAudioException>();
        _backend.Track.ShouldBeNull();
    }

    [Fact]
    public async Task Player_OfAFile_LeavesTheReadingToTheWatch()
    {
        // Arrange
        var file = typeof(AudioPlayerTests).Assembly.Location;

        // Act
        using var player = await _audio.CreatePlayerFromFileAsync(file);

        // Assert
        _backend.Content.ShouldBe(new AudioContent(null, file));
    }

    [Fact]
    public async Task Player_OfAFileThatIsntThere_Throws()
    {
        // Act
        var missing = () => _audio.CreatePlayerFromFileAsync(Path.Combine(Path.GetTempPath(), "missing.m4a"));
        var relative = () => _audio.CreatePlayerFromFileAsync("beep.wav");

        // Assert
        await missing.ShouldThrowAsync<FileNotFoundException>();
        var exception = await relative.ShouldThrowAsync<ArgumentException>();
        exception.Message.ShouldContain("OpenAppPackageFileAsync");
    }

    [Theory]
    [InlineData(null, OtherAudio.GetsQuieter)]
    [InlineData(OtherAudio.Pauses, OtherAudio.Pauses)]
    public void Options_WinOverTheDefaults(OtherAudio? own, OtherAudio expected)
    {
        // Arrange
        _audio.DefaultPlayerOptions = new AudioPlayerOptions { OtherAudio = OtherAudio.GetsQuieter };

        // Act
        using var player = _audio.CreatePlayer(new MemoryStream([1]), own is null ? null : new AudioPlayerOptions { OtherAudio = own.Value });

        // Assert
        _backend.OtherAudio.ShouldBe(expected);
    }

    [Fact]
    public void Settings_StayWithinWhatAWatchCan()
    {
        // Arrange
        using var player = CreatePlayer();

        // Act
        player.Volume = 1.5;
        player.Balance = -2;
        player.Speed = 0.1;
        player.Loop = true;
        Action setNothing = () => player.Speed = double.NaN;

        // Assert
        setNothing.ShouldThrow<ArgumentOutOfRangeException>();
        Track.Settings.ShouldBe(new AudioSettings(1, -1, 0.5, true));
        (player.Volume, player.Balance, player.Speed, player.Loop).ShouldBe((1, -1, 0.5, true));
    }

    [Fact]
    public void Play_OfASoundThatPlays_BeginsAgain()
    {
        // Arrange
        using var player = CreatePlayer();
        player.Play();
        Track.Position = 1;

        // Act
        player.Play();

        // Assert
        Track.Calls.ShouldBe(["play", "seek 0", "play"]);
        player.IsPlaying.ShouldBeTrue();
    }

    [Fact]
    public void Play_AfterPause_GoesOnWhereItWas()
    {
        // Arrange
        using var player = CreatePlayer();
        player.Play();
        Track.Position = 1;

        // Act
        player.Pause();
        var wasPlaying = player.IsPlaying;
        player.Play();

        // Assert
        wasPlaying.ShouldBeFalse();
        player.CurrentPosition.ShouldBe(1);
        Track.Calls.ShouldBe(["play", "pause", "play"]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Stop_GoesBackToTheBeginning(bool isPlaying)
    {
        // Arrange
        using var player = CreatePlayer();
        var endings = 0;
        player.PlaybackEnded += (_, _) => endings++;
        if (isPlaying)
        {
            player.Play();
        }

        // Act
        player.Stop();

        // Assert
        Track.Calls.ShouldBe(isPlaying ? ["play", "pause", "seek 0"] : ["seek 0"]);
        player.IsPlaying.ShouldBeFalse();
        endings.ShouldBe(0);
    }

    [Theory]
    [InlineData(-1, 0)]
    [InlineData(1.5, 1.5)]
    [InlineData(3, 2)]
    public void Seek_StaysInTheSound(double position, double expected)
    {
        // Arrange
        using var player = CreatePlayer();

        // Act
        player.Seek(position);

        // Assert
        player.CurrentPosition.ShouldBe(expected);
    }

    [Fact]
    public async Task End_IsRaisedOnce_AndEndsTheWait()
    {
        // Arrange
        using var player = CreatePlayer();
        var endings = 0;
        player.PlaybackEnded += (_, _) => endings++;
        var playing = player.PlayAsync(TestContext.Current.CancellationToken);
        var wasPlaying = player.IsPlaying;

        // Act
        Track.Listener.OnEnded();
        Track.Listener.OnEnded();
        await playing;

        // Assert
        wasPlaying.ShouldBeTrue();
        player.IsPlaying.ShouldBeFalse();
        endings.ShouldBe(1);
    }

    [Fact]
    public async Task Interruption_EndsTheWait_AndPlayGoesOn()
    {
        // Arrange
        using var player = CreatePlayer();
        var (endings, interruptions) = (0, 0);
        player.PlaybackEnded += (_, _) => endings++;
        player.Interrupted += (_, _) => interruptions++;
        var playing = player.PlayAsync(TestContext.Current.CancellationToken);
        Track.Position = 1;

        // Act
        Track.Listener.OnInterrupted("a call");
        await playing;
        player.Play();

        // Assert
        (endings, interruptions).ShouldBe((0, 1));
        Track.Calls.ShouldBe(["play", "play"]);
        player.CurrentPosition.ShouldBe(1);
    }

    [Fact]
    public async Task Wait_EndsForPauseStopAndDispose()
    {
        // Arrange
        var player = CreatePlayer();

        // Act
        var paused = player.PlayAsync(TestContext.Current.CancellationToken);
        player.Pause();
        var stopped = player.PlayAsync(TestContext.Current.CancellationToken);
        player.Stop();
        var disposed = player.PlayAsync(TestContext.Current.CancellationToken);
        player.Dispose();

        // Assert
        await Task.WhenAll(paused, stopped, disposed).WaitAsync(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Cancellation_StopsTheSound()
    {
        // Arrange
        using var player = CreatePlayer();
        using var cancellation = new CancellationTokenSource();
        var playing = player.PlayAsync(cancellation.Token);

        // Act
        await cancellation.CancelAsync();
        var wait = () => playing;

        // Assert
        await wait.ShouldThrowAsync<OperationCanceledException>();
        Track.Calls.ShouldBe(["play", "pause", "seek 0"]);
        player.IsPlaying.ShouldBeFalse();
    }

    [Fact]
    public async Task Cancellation_OfASoundThatBeganAgain_LeavesTheNewOneAlone()
    {
        // Arrange
        using var player = CreatePlayer();
        using var cancellation = new CancellationTokenSource();
        var first = player.PlayAsync(cancellation.Token);
        player.Play();

        // Act
        await first;
        await cancellation.CancelAsync();

        // Assert
        Track.Calls.ShouldBe(["play", "seek 0", "play"]);
        player.IsPlaying.ShouldBeTrue();
    }

    [Fact]
    public void Dispose_EndsTheSoundOnce_AndNothingPlaysAfterwards()
    {
        // Arrange
        var player = CreatePlayer();
        player.Play();

        // Act
        player.Dispose();
        player.Dispose();
        Action play = player.Play;
        Action set = () => player.Volume = 0.5;

        // Assert
        Track.Calls.ShouldBe(["play", "dispose"]);
        play.ShouldThrow<ObjectDisposedException>();
        set.ShouldThrow<ObjectDisposedException>();
        player.IsPlaying.ShouldBeFalse();
        player.CurrentPosition.ShouldBe(0);
    }

    [Fact]
    public void Dispose_IsTheLastThatSubscribersHearOf()
    {
        // Arrange
        var player = CreatePlayer();
        var events = 0;
        player.PlaybackEnded += (_, _) => events++;
        player.Interrupted += (_, _) => events++;
        player.Play();

        // Act
        player.Dispose();
        Track.Listener.OnEnded();
        Track.Listener.OnInterrupted("too late");

        // Assert
        events.ShouldBe(0);
    }

    private IAudioPlayer CreatePlayer()
    {
        return _audio.CreatePlayer(new MemoryStream([1]));
    }
}
