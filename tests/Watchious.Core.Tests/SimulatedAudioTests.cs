using System.Buffers.Binary;
using Shouldly;
using Watchious.Audio;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

// The preview's sounds, which take as long as on a watch, and its silent recordings.
public sealed class SimulatedAudioTests : IAudioTrackListener, IDisposable
{
    private readonly ManualClock _clock = new();
    private readonly FakeSimulatedWatch _watch;
    private readonly RecordingLoggerProvider _logs = new();
    private readonly SimulatedAudio _audio;
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-audio").FullName;
    private int _endings;

    public SimulatedAudioTests()
    {
        _watch = new FakeSimulatedWatch { Clock = _clock };
        _audio = new SimulatedAudio(_watch, _logs.CreateLogger("Audio"));
    }

    void IAudioTrackListener.OnEnded()
    {
        _endings++;
    }

    void IAudioTrackListener.OnInterrupted(string reason)
    {
        throw new InvalidOperationException(reason);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Sound_TakesItsLength_AndIsInTheLog()
    {
        // Arrange
        using var track = Open(CreateWave(seconds: 2));

        // Act
        track.Play();
        Advance(1.5);
        var (position, early) = (track.Position, _endings);
        Advance(0.5);

        // Assert
        track.Duration.ShouldBe(2);
        (position, early, _endings).ShouldBe((1.5, 0, 1));
        track.Position.ShouldBe(0);
        _watch.IsTicking.ShouldBeFalse();
        _logs.Entries.ShouldHaveSingleItem().Message.ShouldBe($"Plays a sound of {2:F1} s");
    }

    [Theory]
    [InlineData(false, 0)]
    [InlineData(true, 0.5)]
    public void Sound_AtItsEnd_GoesBackToTheBeginning(bool isLooping, double expected)
    {
        // Arrange
        using var track = Open(CreateWave(seconds: 2));
        track.Apply(new AudioSettings(1, 0, 1, isLooping));
        track.Seek(1);
        track.Play();

        // Act
        Advance(1);
        Advance(0.5);

        // Assert
        track.Position.ShouldBe(expected);
    }

    [Theory]
    [InlineData(2, false, 1, 1)]
    [InlineData(0.5, false, 0, 0)]
    [InlineData(1, true, 1, 0)]
    public void Speed_AndLoop_CountToo(double speed, bool isLooping, double advance, int expected)
    {
        // Arrange
        using var track = Open(CreateWave(seconds: isLooping ? 1 : 2));
        track.Apply(new AudioSettings(1, 0, speed, isLooping));

        // Act
        track.Play();
        Advance(advance);

        // Assert
        _endings.ShouldBe(expected);
        _watch.IsTicking.ShouldBe(expected == 0);
    }

    [Fact]
    public void Speed_ThatChangesMeanwhile_CountsFromThen()
    {
        // Arrange
        using var track = Open(CreateWave(seconds: 10));
        track.Play();
        Advance(2);

        // Act
        track.Apply(new AudioSettings(1, 0, 2, false));
        Advance(2);

        // Assert
        track.Position.ShouldBe(6);
    }

    [Fact]
    public void Pause_KeepsThePlace_AndSeekChangesIt()
    {
        // Arrange
        using var track = Open(CreateWave(seconds: 10));
        track.Play();
        Advance(2);

        // Act
        track.Pause();
        Advance(2);
        var paused = track.Position;
        track.Seek(5);
        track.Play();
        Advance(1);

        // Assert
        (paused, track.Position).ShouldBe((2, 6));
    }

    [Fact]
    public void Sound_ThatBeginsAgain_EndsOnce_AndThenNothingTicks()
    {
        // Arrange
        using var track = Open(CreateWave(seconds: 1));
        track.Play();
        track.Seek(0);

        // Act
        track.Play();
        Advance(1);

        // Assert
        _endings.ShouldBe(1);
        _watch.IsTicking.ShouldBeFalse();
    }

    [Fact]
    public void Sound_ThatIsntAWave_HasALengthFromItsSize()
    {
        // Act
        using var track = Open(new byte[32_000]);

        // Assert
        track.Duration.ShouldBe(2);
    }

    [Fact]
    public void Wave_WithOtherPartsBeforeTheSound_HasItsOwnLength()
    {
        // Arrange
        var wave = CreateWave(seconds: 1);
        byte[] list = [.. "LIST"u8, 3, 0, 0, 0, 1, 2, 3, 0];

        // Act
        using var track = Open([.. wave[..36], .. list, .. wave[36..]]);

        // Assert
        track.Duration.ShouldBe(1);
    }

    // A stream's header says a length that never came, and a damaged one a speed of 0.
    [Theory]
    [InlineData(40, uint.MaxValue, 1)]
    [InlineData(28, 0, 32_000)]
    public void Wave_WithAWrongHeader_StillHasALength(int place, uint value, double expected)
    {
        // Arrange
        var wave = CreateWave(seconds: 1);
        BinaryPrimitives.WriteUInt32LittleEndian(wave.AsSpan(place), value);

        // Act
        using var track = Open(wave);

        // Assert
        track.Duration.ShouldBe(expected);
    }

    [Fact]
    public async Task Recording_IsAsLongAsItTook()
    {
        // Arrange
        var file = Path.Combine(_folder, "memo.m4a");
        var recording = await _audio.RecordAsync(file, new AudioRecorderOptions(), () => { });

        // Act
        _clock.Advance(TimeSpan.FromSeconds(3));
        await recording.StopAsync();
        using var track = _audio.Open(new AudioContent(null, file), OtherAudio.KeepsPlaying, this);

        // Assert
        track.Duration.ShouldBe(3);
        _logs.Entries.ShouldHaveSingleItem().Message.ShouldBe("Records");
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Background_IsAllowedAsInTheProject(bool isAllowed)
    {
        // Arrange
        var watch = new FakeSimulatedWatch { CanRecordInBackground = isAllowed };

        // Act
        var audio = new SimulatedAudio(watch, _logs.CreateLogger("Audio"));

        // Assert
        audio.CanRecordInBackground.ShouldBe(isAllowed);
    }

    private IAudioTrack Open(byte[] sound)
    {
        return _audio.Open(new AudioContent(sound, null), OtherAudio.KeepsPlaying, this);
    }

    private void Advance(double seconds)
    {
        _clock.Advance(TimeSpan.FromSeconds(seconds));
        _watch.Tick();
    }

    // Of 16 bits and 16,000 samples a second.
    private static byte[] CreateWave(int seconds)
    {
        const int BytesPerSecond = 32_000;
        var wave = new byte[44 + seconds * BytesPerSecond];
        "RIFF"u8.CopyTo(wave);
        "WAVEfmt "u8.CopyTo(wave.AsSpan(8));
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(16), 16);
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(28), BytesPerSecond);
        "data"u8.CopyTo(wave.AsSpan(36));
        BinaryPrimitives.WriteInt32LittleEndian(wave.AsSpan(40), seconds * BytesPerSecond);
        return wave;
    }
}
