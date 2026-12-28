using Watchious.Essentials;

namespace Watchious.Audio;

// Without a watch, not even a simulated one.
internal sealed class UnavailableAudio : IAudioBackend
{
    public bool CanRecord => false;

    public bool CanRecordInBackground => false;

    public IAudioTrack Open(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener)
    {
        throw new FeatureNotSupportedException("Only a watch, the preview and live mode play sounds.");
    }

    public Task<IAudioRecording> RecordAsync(string filePath, AudioRecorderOptions options, Action interrupted)
    {
        throw new FeatureNotSupportedException("Only a watch, the preview and live mode record.");
    }
}
