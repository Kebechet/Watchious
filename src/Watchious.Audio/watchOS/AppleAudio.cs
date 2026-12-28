using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Audio;

// AVAudioPlayer and AVAudioRecorder through the SwiftUI host (watchOS/Audio.swift).
internal sealed partial class AppleAudio : IAudioBackend
{
    // The registered instance, which the native callback (static by nature) reaches. The service is a singleton.
    private static AppleAudio? _current;

    private readonly ILogger _logger;
    private readonly ConcurrentDictionary<long, Action<Event, string>> _listeners = new();
    private long _lastId;

    public unsafe AppleAudio(ILogger logger)
    {
        _logger = logger;
        _current = this;
        SetCallback(&OnEvent);
    }

    // The numbers are in Audio.swift too.
    private enum Event
    {
        Ended = 0,
        Interrupted = 1,
        Started = 2,
        Failed = 3,
    }

    public bool CanRecord => true;

    public bool CanRecordInBackground => ReadCanRecordInBackground() != 0;

    public IAudioTrack Open(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener)
    {
        var id = Listen((happened, reason) =>
        {
            if (happened == Event.Ended)
            {
                listener.OnEnded();
            }
            else
            {
                listener.OnInterrupted(reason);
            }
        });
        var sound = OpenSound(id, content.Bytes, content.Bytes?.Length ?? 0, content.FilePath, (int)otherAudio);
        if (sound.IsInvalid)
        {
            _listeners.TryRemove(id, out _);
            throw new FailedToLoadAudioException("The watch can't play this sound.");
        }

        return new Track(this, id, sound);
    }

    public async Task<IAudioRecording> RecordAsync(string filePath, AudioRecorderOptions options, Action interrupted)
    {
        var recording = new Recording(this, interrupted, _logger);
        recording.Id = Listen(recording.OnEvent);
        Record(recording.Id, filePath, options.SampleRate, options.BitRate);
        await recording.Started;
        return recording;
    }

    private long Listen(Action<Event, string> listener)
    {
        var id = Interlocked.Increment(ref _lastId);
        _listeners[id] = listener;
        return id;
    }

    // The native callback must not let exceptions escape into Swift.
    [UnmanagedCallersOnly]
    private static unsafe void OnEvent(long id, int happened, byte* reason)
    {
        try
        {
            if (_current?._listeners.TryGetValue(id, out var listener) == true)
            {
                listener((Event)happened, Marshal.PtrToStringUTF8((nint)reason) ?? "");
            }
        }
        catch (Exception exception)
        {
            _current?._logger.LogError(exception, "An audio callback threw.");
        }
    }

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_set_callback")]
    private static unsafe partial void SetCallback(delegate* unmanaged<long, int, byte*, void> onEvent);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_can_record_in_background")]
    private static partial int ReadCanRecordInBackground();

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_open", StringMarshalling = StringMarshalling.Utf8)]
    private static partial Sound OpenSound(long id, byte[]? bytes, int length, string? path, int otherAudio);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_close")]
    private static partial void CloseSound(nint sound);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_duration")]
    private static partial double ReadDuration(Sound sound);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_position")]
    private static partial double ReadPosition(Sound sound);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_apply")]
    private static partial void Apply(Sound sound, float volume, float balance, float speed, int isLooping);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_play")]
    private static partial void Play(Sound sound);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_pause")]
    private static partial void Pause(Sound sound);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_seek")]
    private static partial void Seek(Sound sound, double position);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_record", StringMarshalling = StringMarshalling.Utf8)]
    private static partial void Record(long id, string path, int sampleRate, int bitRate);

    [LibraryImport("__Internal", EntryPoint = "watchious_audio_stop_recording")]
    private static partial void StopRecording(long id);

    private sealed class Sound() : SafeHandle(0, ownsHandle: true)
    {
        public override bool IsInvalid => handle == 0;

        protected override bool ReleaseHandle()
        {
            CloseSound(handle);
            return true;
        }
    }

    private sealed class Track(AppleAudio audio, long id, Sound sound) : IAudioTrack
    {
        public double Duration { get; } = ReadDuration(sound);

        public double Position => ReadPosition(sound);

        public void Apply(AudioSettings settings)
        {
            AppleAudio.Apply(sound, (float)settings.Volume, (float)settings.Balance, (float)settings.Speed, settings.Loop ? 1 : 0);
        }

        public void Play()
        {
            AppleAudio.Play(sound);
        }

        public void Pause()
        {
            AppleAudio.Pause(sound);
        }

        public void Seek(double position)
        {
            AppleAudio.Seek(sound, position);
        }

        public void Dispose()
        {
            audio._listeners.TryRemove(id, out _);
            sound.Dispose();
        }
    }

    private sealed class Recording(AppleAudio audio, Action interrupted, ILogger logger) : IAudioRecording
    {
        private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly TaskCompletionSource _ended = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public long Id { get; set; }

        public Task Started => _started.Task;

        public Task StopAsync()
        {
            StopRecording(Id);
            return _ended.Task;
        }

        public void OnEvent(Event happened, string reason)
        {
            switch (happened)
            {
                case Event.Started:
                    _started.TrySetResult();
                    break;
                case Event.Interrupted:
                    logger.LogInformation("The watch ended a recording: {Reason}", reason);
                    interrupted();
                    break;
                case Event.Failed:
                    audio._listeners.TryRemove(Id, out _);
                    _started.TrySetException(new FailedToStartRecordingException($"The watch didn't start the recording: {reason}"));
                    break;
                default:
                    audio._listeners.TryRemove(Id, out _);
                    _ended.TrySetResult();
                    break;
            }
        }
    }
}
