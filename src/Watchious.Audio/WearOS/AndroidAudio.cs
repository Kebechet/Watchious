using Android.Content;
using Android.Content.PM;
using Android.Media;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Audio.WearOS;

internal sealed class AndroidAudio(IBackgroundRecording? background, ILogger<AndroidAudio> logger) : IAudioBackend
{
    private static Context Context => Android.App.Application.Context;

    public bool CanRecord => Context.PackageManager!.HasSystemFeature(PackageManager.FeatureMicrophone);

    public bool CanRecordInBackground => background?.IsDeclared == true;

    public IAudioTrack Open(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener)
    {
        return new AndroidTrack(content, otherAudio, listener);
    }

    public async Task<IAudioRecording> RecordAsync(string filePath, AudioRecorderOptions options, Action interrupted)
    {
        var inBackground = options.Background is null ? null : background;
        if (inBackground is not null)
        {
            // First, as Android gives the microphone to an app off the screen only through it.
            await inBackground.StartAsync(options.Background!.Text, options.Background.Route);
        }

        var recording = new AndroidRecording(Context, inBackground, interrupted, logger);
        try
        {
            await Task.Run(() => recording.Start(filePath, options));
            return recording;
        }
        catch (Exception exception) when (exception is Java.Lang.RuntimeException or Java.IO.IOException)
        {
            recording.Release();
            throw new FailedToStartRecordingException($"Android didn't start the recording: {exception.Message}", exception);
        }
    }
}
