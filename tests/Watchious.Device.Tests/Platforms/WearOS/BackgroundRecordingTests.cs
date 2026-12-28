using Android.App;
using Watchious.Audio;
using Xunit;

namespace Watchious.DeviceTests;

public sealed class BackgroundRecordingTests(IAudioManager audio) : IDisposable
{
    private const string Text = "Watchious's memo";

    private IAudioRecorder? _recorder;

    public void Dispose()
    {
        _recorder?.Dispose();
    }

    public async Task OngoingActivityIsThereWhileTheAppRecords()
    {
        // Arrange
        _recorder = audio.CreateRecorder(new AudioRecorderOptions { Background = new BackgroundRecording { Text = Text } });

        // Act
        await _recorder.StartAsync();
        // Android would otherwise hold it back for ten.
        await Eventually.IsTrueAsync(IsShown, TimeSpan.FromSeconds(8));
        await _recorder.StopAsync();

        // Assert
        await Eventually.IsTrueAsync(() => !IsShown());
    }

    public async Task RecordingOnTheScreenShowsNothing()
    {
        // Arrange
        _recorder = audio.CreateRecorder();

        // Act
        await _recorder.StartAsync();
        await Task.Delay(500);

        // Assert
        Assert.False(IsShown());
    }

    private static bool IsShown()
    {
        return NotificationManager.FromContext(Application.Context)!.GetActiveNotifications()!
            .Any(notification => notification.Notification!.Extras!.GetString(Notification.ExtraText) == Text);
    }
}
