using Watchious.Audio;
using Watchious.Essentials;

namespace Watchious.Core.Tests;

internal sealed class FakeAudioBackend : IAudioBackend
{
    public bool CanRecord { get; set; } = true;

    public bool CanRecordInBackground { get; set; }

    public AudioContent Content { get; private set; }

    public OtherAudio? OtherAudio { get; private set; }

    public FakeTrack? Track { get; private set; }

    public List<FakeRecording> Recordings { get; } = [];

    // The watch's refusal of the microphone.
    public Exception? Refusal { get; set; }

    public IAudioTrack Open(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener)
    {
        (Content, OtherAudio) = (content, otherAudio);
        Track = new FakeTrack(listener);
        return Track;
    }

    public Task<IAudioRecording> RecordAsync(string filePath, AudioRecorderOptions options, Action interrupted)
    {
        if (Refusal is not null)
        {
            return Task.FromException<IAudioRecording>(Refusal);
        }

        var recording = new FakeRecording(filePath, options, interrupted);
        Recordings.Add(recording);
        return Task.FromResult<IAudioRecording>(recording);
    }
}

// A sound of two seconds, which plays until a test says that it has ended.
internal sealed class FakeTrack(IAudioTrackListener listener) : IAudioTrack
{
    public List<string> Calls { get; } = [];

    public IAudioTrackListener Listener => listener;

    public AudioSettings Settings { get; private set; }

    public double Duration => 2;

    public double Position { get; set; }

    public void Apply(AudioSettings settings)
    {
        Settings = settings;
    }

    public void Play()
    {
        Calls.Add("play");
    }

    public void Pause()
    {
        Calls.Add("pause");
    }

    public void Seek(double position)
    {
        Position = position;
        Calls.Add($"seek {position}");
    }

    public void Dispose()
    {
        Calls.Add("dispose");
    }
}

internal sealed class FakeRecording(string filePath, AudioRecorderOptions options, Action interrupted) : IAudioRecording
{
    public string FilePath => filePath;

    public AudioRecorderOptions Options => options;

    public Action Interrupt => interrupted;

    public int Stops { get; private set; }

    public Exception? Failure { get; set; }

    // Set by a test in which the watch takes its time to end the recording.
    public Task Ending { get; set; } = Task.CompletedTask;

    public Task StopAsync()
    {
        Stops++;
        return Failure is null ? Ending : Task.FromException(Failure);
    }
}
