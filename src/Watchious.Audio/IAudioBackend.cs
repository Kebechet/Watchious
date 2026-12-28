using Watchious.Essentials;

namespace Watchious.Audio;

internal interface IAudioBackend
{
    bool CanRecord { get; }

    // Whether the app's project has WatchiousBackgroundRecording.
    bool CanRecordInBackground { get; }

    IAudioTrack Open(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener);

    // Ends once it records. The interruption comes at most once, and the recording is over then.
    Task<IAudioRecording> RecordAsync(string filePath, AudioRecorderOptions options, Action interrupted);
}

// A sound in memory or in a file.
internal readonly record struct AudioContent(byte[]? Bytes, string? FilePath);

// AudioPlayer calls it one call at a time, and never after Dispose.
internal interface IAudioTrack : IDisposable
{
    double Duration { get; }

    double Position { get; }

    void Apply(AudioSettings settings);

    void Play();

    void Pause();

    void Seek(double position);
}

internal readonly record struct AudioSettings(double Volume, double Balance, double Speed, bool Loop);

internal interface IAudioTrackListener
{
    // It is back at its beginning.
    void OnEnded();

    // It is paused.
    void OnInterrupted(string reason);
}

internal interface IAudioRecording
{
    // The file is complete once it ends. After an interruption it does nothing.
    Task StopAsync();
}
