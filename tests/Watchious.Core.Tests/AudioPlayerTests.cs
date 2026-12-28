using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Watchious.Audio;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AudioPlayerTests
{
    private readonly FakeAudioBackend _backend = new();
    private readonly AudioManager _audio;

    public AudioPlayerTests()
    {
        _audio = new AudioManager(
            _backend, new FakePermissions(), new FolderFileSystem(Path.GetTempPath()), new FakeAppLifecycle(), TestWatchEvents.Unguarded, NullLogger<AudioManager>.Instance);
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

    [Theory]
    [InlineData(-5, 0, -1, 0.5)]
    [InlineData(5, 1, 1, 2)]
    public void Settings_StayWithinWhatAWatchCan(double value, double volume, double balance, double speed)
    {
        // Arrange
        using var player = CreatePlayer();

        // Act
        player.Volume = value;
        player.Balance = value;
        player.Speed = value;
        player.Loop = true;
        Action setNothing = () => player.Speed = double.NaN;

        // Assert
        setNothing.ShouldThrow<ArgumentOutOfRangeException>();
        Track.Settings.ShouldBe(new AudioSettings(volume, balance, speed, true));
        (player.Volume, player.Balance, player.Speed, player.Loop).ShouldBe((volume, balance, speed, true));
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

    // The page draws itself after the wait, on another thread than the one that ends the sound, and nothing draws it again.
    [Fact]
    public async Task End_HasStoppedThePlayer_BeforeTheWaitEnds()
    {
        // Arrange
        using var player = CreatePlayer();
        var testContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new InstantContext());
        var isPlayingAfterwards = PlayAndReadAsync(player);
        SynchronizationContext.SetSynchronizationContext(testContext);

        // Act
        Track.Listener.OnEnded();

        // Assert
        (await isPlayingAfterwards).ShouldBeFalse();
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
    public async Task Cancellation_BeforeTheSound_PlaysNothing()
    {
        // Arrange
        using var player = CreatePlayer();

        // Act
        var play = () => player.PlayAsync(new CancellationToken(canceled: true));

        // Assert
        await play.ShouldThrowAsync<OperationCanceledException>();
        Track.Calls.ShouldBeEmpty();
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
    public async Task Cancellation_ThatComesTooLate_LeavesWhatPlaysByThenAlone()
    {
        // Arrange
        using var player = CreatePlayer();
        var playing = await CancelButWaitAsync(player);

        // Act
        player.Play();
        playing.Continue();

        // Assert
        Track.Calls.ShouldBe(["play", "seek 0", "play"]);
        player.IsPlaying.ShouldBeTrue();
        playing.Task.IsCanceled.ShouldBeTrue();
    }

    [Fact]
    public async Task Cancellation_ThatComesAfterDispose_DoesNothing()
    {
        // Arrange
        var player = CreatePlayer();
        var playing = await CancelButWaitAsync(player);

        // Act
        player.Dispose();
        playing.Continue();

        // Assert
        Track.Calls.ShouldBe(["play", "dispose"]);
        playing.Task.IsCanceled.ShouldBeTrue();
    }

    [Fact]
    public void Dispose_EndsTheSoundOnce_AndNothingPlaysAfterwards()
    {
        // Arrange
        var player = CreatePlayer();
        player.Play();
        Track.Position = 1;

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

    // A sound whose PlayAsync was cancelled but hasn't gone on yet, as when another thread is faster.
    private static async Task<(Task Task, Action Continue)> CancelButWaitAsync(IAudioPlayer player)
    {
        var context = new HeldBackContext();
        var original = SynchronizationContext.Current;
        using var cancellation = new CancellationTokenSource();
        SynchronizationContext.SetSynchronizationContext(context);
        Task playing;
        try
        {
            playing = player.PlayAsync(cancellation.Token);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(original);
        }

        await cancellation.CancelAsync();
        return (playing, context.Continue);
    }

    private static async Task<bool> PlayAndReadAsync(IAudioPlayer player)
    {
        await player.PlayAsync(CancellationToken.None);
        return player.IsPlaying;
    }

    private IAudioPlayer CreatePlayer()
    {
        return _audio.CreatePlayer(new MemoryStream([1]));
    }

    private sealed class InstantContext : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state)
        {
            d(state);
        }
    }

    private sealed class HeldBackContext : SynchronizationContext
    {
        private readonly List<Action> _posted = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            _posted.Add(() => d(state));
        }

        public void Continue()
        {
            _posted.Count.ShouldBe(1);
            _posted[0]();
        }
    }
}
