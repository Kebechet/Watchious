using Microsoft.Extensions.Logging.Abstractions;
using Shouldly;
using Watchious.Audio;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AudioRecorderTests
{
    private static readonly string Folder = Path.GetTempPath();
    private static readonly string Memo = Path.Combine(Folder, "memo.m4a");

    private readonly FakeAudioBackend _backend = new();
    private readonly FakePermissions _permissions = new();
    private readonly FakeAppLifecycle _lifecycle = new();
    private readonly AudioManager _audio;

    public AudioRecorderTests()
    {
        _audio = new AudioManager(
            _backend, _permissions, new FolderFileSystem(Folder), _lifecycle, TestWatchEvents.Unguarded, NullLogger<AudioManager>.Instance);
    }

    [Fact]
    public async Task Recording_GoesIntoTheFile()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();

        // Act
        await recorder.StartAsync(Memo);
        var wasRecording = recorder.IsRecording;
        var memo = await recorder.StopAsync();

        // Assert
        _permissions.Asked.ShouldBe([typeof(Permissions.Microphone)]);
        var recording = _backend.Recordings.ShouldHaveSingleItem();
        (recording.FilePath, recording.Stops).ShouldBe((Memo, 1));
        (recording.Options.SampleRate, recording.Options.BitRate).ShouldBe((44_100, 64_000));
        memo.GetFilePath().ShouldBe(Memo);
        wasRecording.ShouldBeTrue();
        recorder.IsRecording.ShouldBeFalse();
    }

    [Fact]
    public async Task Recording_WithoutAFile_GoesIntoANewOneInTheCache()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();

        // Act
        await recorder.StartAsync();
        var first = await recorder.StopAsync();
        await recorder.StartAsync();
        var second = await recorder.StopAsync();

        // Assert
        Path.GetDirectoryName(first.GetFilePath()).ShouldBe(Path.TrimEndingDirectorySeparator(Folder));
        Path.GetExtension(first.GetFilePath()).ShouldBe(".m4a");
        second.GetFilePath().ShouldNotBe(first.GetFilePath());
    }

    [Theory]
    [InlineData("memo.m4a")]
    [InlineData("/memo.wav")]
    [InlineData("")]
    public async Task Recording_IntoAnotherKindOfFile_Throws(string filePath)
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();

        // Act
        var start = () => recorder.StartAsync(filePath.StartsWith('/') ? Path.Combine(Folder, filePath[1..]) : filePath);

        // Assert
        await start.ShouldThrowAsync<ArgumentException>();
        _permissions.Asked.ShouldBeEmpty();
        recorder.IsRecording.ShouldBeFalse();
    }

    [Fact]
    public async Task Start_WithoutThePermission_Throws_AndCanBeTriedAgain()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        _permissions.Answers[typeof(Permissions.Microphone)] = PermissionStatus.Denied;

        // Act
        var start = () => recorder.StartAsync();

        // Assert
        await start.ShouldThrowAsync<PermissionException>();
        _backend.Recordings.ShouldBeEmpty();
        _permissions.Answers.Clear();
        await start();
        recorder.IsRecording.ShouldBeTrue();
    }

    [Fact]
    public async Task Start_ThatTheWatchRefuses_Throws_AndCanBeTriedAgain()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        _backend.Refusal = new FailedToStartRecordingException("A call");

        // Act
        var start = () => recorder.StartAsync();

        // Assert
        await start.ShouldThrowAsync<FailedToStartRecordingException>();
        recorder.IsRecording.ShouldBeFalse();
        _backend.Refusal = null;
        await start();
        recorder.IsRecording.ShouldBeTrue();
    }

    [Fact]
    public async Task Start_OnAWatchWithoutAMicrophone_Throws()
    {
        // Arrange
        _backend.CanRecord = false;
        using var recorder = _audio.CreateRecorder();

        // Act
        var start = () => recorder.StartAsync();

        // Assert
        recorder.CanRecordAudio.ShouldBeFalse();
        await start.ShouldThrowAsync<FeatureNotSupportedException>();
        _permissions.Asked.ShouldBeEmpty();
    }

    [Fact]
    public async Task Background_NeedsTheProjectsProperty()
    {
        // Arrange
        _audio.DefaultRecorderOptions = new AudioRecorderOptions { Background = new BackgroundRecording { Text = "Recording a memo" } };
        using var recorder = _audio.CreateRecorder();

        // Act
        var start = () => recorder.StartAsync();

        // Assert
        var exception = await start.ShouldThrowAsync<FeatureNotSupportedException>();
        exception.Message.ShouldContain("<WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>");
        _backend.CanRecordInBackground = true;
        await start();
        _backend.Recordings.ShouldHaveSingleItem().Options.Background!.Text.ShouldBe("Recording a memo");
    }

    [Fact]
    public async Task SecondStart_Throws_AlsoWhileTheUserIsAsked()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        _permissions.Question = new TaskCompletionSource<PermissionStatus>();
        var first = recorder.StartAsync();
        var second = () => recorder.StartAsync();

        // Act
        await second.ShouldThrowAsync<InvalidOperationException>();
        var isRecordingYet = recorder.IsRecording;
        _permissions.Question.SetResult(PermissionStatus.Granted);
        await first;

        // Assert
        await second.ShouldThrowAsync<InvalidOperationException>();
        isRecordingYet.ShouldBeFalse();
        recorder.IsRecording.ShouldBeTrue();
        _backend.Recordings.Count.ShouldBe(1);
    }

    [Fact]
    public async Task Stop_WithoutAStart_Throws()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();

        // Act
        var stop = () => recorder.StopAsync();

        // Assert
        await stop.ShouldThrowAsync<InvalidOperationException>();
    }

    [Fact]
    public async Task Stop_WhileTheUserIsAsked_Throws_AndTheRecordingBegins()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        _permissions.Question = new TaskCompletionSource<PermissionStatus>();
        var start = recorder.StartAsync();

        // Act
        var stop = () => recorder.StopAsync();

        // Assert
        await stop.ShouldThrowAsync<InvalidOperationException>();
        _permissions.Question.SetResult(PermissionStatus.Granted);
        await start;
        recorder.IsRecording.ShouldBeTrue();
    }

    [Fact]
    public async Task Interruption_IsRaised_AndStopGivesWhatCameBefore()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        var interruptions = 0;
        recorder.Interrupted += (_, _) => interruptions++;
        await recorder.StartAsync(Memo);

        // Act
        _backend.Recordings[0].Interrupt();
        var wasRecording = recorder.IsRecording;
        var memo = await recorder.StopAsync();

        // Assert
        interruptions.ShouldBe(1);
        wasRecording.ShouldBeFalse();
        memo.GetFilePath().ShouldBe(Memo);
    }

    [Fact]
    public async Task Interruption_LetsTheRecorderStartAgain()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        var interruptions = 0;
        recorder.Interrupted += (_, _) => interruptions++;
        await recorder.StartAsync();
        _backend.Recordings[0].Interrupt();

        // Act
        await recorder.StartAsync();

        // Assert
        recorder.IsRecording.ShouldBeTrue();
        interruptions.ShouldBe(1);
    }

    [Fact]
    public async Task LeavingTheScreen_EndsARecording()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        var interruptions = 0;
        recorder.Interrupted += (_, _) => interruptions++;
        await recorder.StartAsync(Memo);

        // Act
        _lifecycle.ChangeTo(AppState.Inactive);
        var withTheWristDown = recorder.IsRecording;
        _lifecycle.ChangeTo(AppState.Background);
        var offTheScreen = recorder.IsRecording;
        _backend.Recordings[0].Interrupt();
        _lifecycle.ChangeTo(AppState.Background);
        var stops = _backend.Recordings[0].Stops;
        var memo = await recorder.StopAsync();

        // Assert
        withTheWristDown.ShouldBeTrue();
        offTheScreen.ShouldBeFalse();
        interruptions.ShouldBe(1);
        stops.ShouldBe(1);
        memo.GetFilePath().ShouldBe(Memo);
    }

    [Fact]
    public async Task LeavingTheScreen_WhileTheUserIsAsked_EndsTheRecording()
    {
        // Arrange
        using var recorder = _audio.CreateRecorder();
        var interruptions = 0;
        recorder.Interrupted += (_, _) => interruptions++;
        _permissions.Question = new TaskCompletionSource<PermissionStatus>();
        var start = recorder.StartAsync();

        // Act
        _lifecycle.ChangeTo(AppState.Background);
        _permissions.Question.SetResult(PermissionStatus.Granted);
        await start;

        // Assert
        interruptions.ShouldBe(1);
        recorder.IsRecording.ShouldBeFalse();
        _backend.Recordings[0].Stops.ShouldBe(1);
    }

    [Fact]
    public async Task LeavingTheScreen_LetsARecordingWithBackgroundGoOn()
    {
        // Arrange
        _backend.CanRecordInBackground = true;
        using var recorder = _audio.CreateRecorder(new AudioRecorderOptions { Background = new BackgroundRecording() });
        await recorder.StartAsync();

        // Act
        _lifecycle.ChangeTo(AppState.Background);
        var hasGoneOn = recorder.IsRecording;
        await recorder.StopAsync();
        await recorder.StartAsync();

        // Assert
        hasGoneOn.ShouldBeTrue();
        recorder.IsRecording.ShouldBeTrue();
    }

    [Fact]
    public async Task LeavingTheScreen_AfterTheEnd_DoesNothing()
    {
        // Arrange
        var recorder = _audio.CreateRecorder();
        var interruptions = 0;
        recorder.Interrupted += (_, _) => interruptions++;
        await recorder.StartAsync();
        await recorder.StopAsync();

        // Act
        _lifecycle.ChangeTo(AppState.Background);
        var hasSubscribers = _lifecycle.HasSubscribers;
        recorder.Dispose();

        // Assert
        interruptions.ShouldBe(0);
        hasSubscribers.ShouldBeTrue();
        _lifecycle.HasSubscribers.ShouldBeFalse();
    }

    [Fact]
    public async Task Dispose_EndsTheRecording_AndIsTheLastThatSubscribersHearOf()
    {
        // Arrange
        var recorder = _audio.CreateRecorder();
        var interruptions = 0;
        recorder.Interrupted += (_, _) => interruptions++;
        await recorder.StartAsync();

        // Act
        recorder.Dispose();
        _backend.Recordings[0].Interrupt();
        var start = () => recorder.StartAsync();

        // Assert
        _backend.Recordings[0].Stops.ShouldBe(1);
        recorder.IsRecording.ShouldBeFalse();
        interruptions.ShouldBe(0);
        await start.ShouldThrowAsync<ObjectDisposedException>();
    }

    [Fact]
    public async Task Dispose_WhenTheRecordingCantBeEnded_IsReported()
    {
        // Arrange
        var failures = new List<string>();
        var events = new WatchEvents((name, exception) => failures.Add($"{name}: {exception.Message}"));
        var audio = new AudioManager(_backend, _permissions, new FolderFileSystem(Folder), _lifecycle, events, NullLogger<AudioManager>.Instance);
        var recorder = audio.CreateRecorder();
        await recorder.StartAsync();
        _backend.Recordings[0].Failure = new IOException("The disk is full.");

        // Act
        recorder.Dispose();

        // Assert
        failures.ShouldBe(["IAudioRecorder: The disk is full."]);
    }

    [Fact]
    public async Task Dispose_WhileTheUserIsAsked_RecordsNothing()
    {
        // Arrange
        var recorder = _audio.CreateRecorder();
        _permissions.Question = new TaskCompletionSource<PermissionStatus>();
        var start = recorder.StartAsync();

        // Act
        recorder.Dispose();
        _permissions.Question.SetResult(PermissionStatus.Granted);
        await start;

        // Assert
        _backend.Recordings.ShouldHaveSingleItem().Stops.ShouldBe(1);
        recorder.IsRecording.ShouldBeFalse();
    }
}
