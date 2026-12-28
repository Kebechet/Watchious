using System.Diagnostics;
using Watchious.Audio;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class AudioTests(IAudioManager audio, IFileSystem files) : IDisposable
{
    private const double BeepSeconds = 0.6;

    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        _disposables.ForEach(disposable => disposable.Dispose());
    }

    public async Task SoundPlaysToItsEndAndAgain()
    {
        // Arrange
        var beep = await CreateBeepAsync();
        var endings = 0;
        beep.PlaybackEnded += (_, _) => Interlocked.Increment(ref endings);

        // Act
        var time = Stopwatch.StartNew();
        await PlayAsync(beep);
        var first = time.Elapsed.TotalSeconds;
        var positionAtTheEnd = beep.CurrentPosition;
        await PlayAsync(beep);

        // Assert
        Assert.InRange(beep.Duration, BeepSeconds - 0.05, BeepSeconds + 0.05);
        Assert.InRange(first, BeepSeconds - 0.1, BeepSeconds + 5);
        Assert.Equal(0, positionAtTheEnd);
        Assert.False(beep.IsPlaying);
        await Eventually.IsTrueAsync(() => endings == 2);
    }

    public async Task SoundGoesOnWhereItWasPaused()
    {
        // Arrange
        var beep = await CreateBeepAsync();
        beep.Loop = true;
        beep.Speed = 0.5;

        // Act
        beep.Seek(0.3);
        beep.Play();
        await Eventually.IsTrueAsync(() => beep.CurrentPosition > 0.3);
        beep.Pause();
        await Task.Delay(300);
        var paused = beep.CurrentPosition;
        await Task.Delay(300);
        var later = beep.CurrentPosition;
        beep.Stop();
        await Eventually.IsTrueAsync(() => beep.CurrentPosition == 0);

        // Assert
        Assert.True(paused > 0, $"It was paused at {paused}.");
        Assert.Equal(paused, later);
        Assert.False(beep.IsPlaying);
    }

    public async Task SoundThatIsNoneThrows()
    {
        // Arrange
        await using var json = await files.OpenAppPackageFileAsync("seed.json");

        // Assert
        Assert.Throws<FailedToLoadAudioException>(() => audio.CreatePlayer(json));
    }

    public async Task RecordingCanBePlayed()
    {
        // Arrange
        Assert.SkipUnless(Watch.CanAllowMicrophone, "The simulator would ask the user.");
        var recorder = audio.CreateRecorder();
        _disposables.Add(recorder);
        await recorder.StartAsync();
        var wasRecording = recorder.IsRecording;

        // Act
        await Task.Delay(TimeSpan.FromSeconds(2));
        var recording = await recorder.StopAsync();
        var player = await audio.CreatePlayerFromFileAsync(recording.GetFilePath());
        _disposables.Add(player);

        // Assert
        Assert.True(wasRecording);
        Assert.False(recorder.IsRecording);
        Assert.InRange(player.Duration, 1, 4);
    }

    public async Task RecordingThatEndsAtOnceCanBePlayed()
    {
        // Arrange
        Assert.SkipUnless(Watch.CanAllowMicrophone, "The simulator would ask the user.");
        var recorder = audio.CreateRecorder();
        _disposables.Add(recorder);

        // Act
        await recorder.StartAsync();
        var recording = await recorder.StopAsync();
        var player = audio.CreatePlayer(recording.GetAudioStream());
        _disposables.Add(player);

        // Assert
        Assert.True(player.Duration > 0);
    }

    private async Task<IAudioPlayer> CreateBeepAsync()
    {
        await using var file = await files.OpenAppPackageFileAsync("beep.wav");
        var beep = audio.CreatePlayer(file);
        _disposables.Add(beep);
        return beep;
    }

    private static async Task PlayAsync(IAudioPlayer sound)
    {
        await sound.PlayAsync().WaitAsync(TimeSpan.FromSeconds(20));
    }
}
