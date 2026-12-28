using System.Buffers.Binary;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Audio;

// The preview and live mode make no sound: they write what a watch would play, which takes as long as on a watch. A recording is as
// long as the time it took, and silent.
internal sealed class SimulatedAudio(ISimulatedWatch watch, ILogger logger) : IAudioBackend
{
    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    public bool CanRecord => true;

    public bool CanRecordInBackground => watch.CanRecordInBackground;

    public IAudioTrack Open(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener)
    {
        return new Track(watch, logger, listener, SilentWave.ReadDuration(content.Bytes ?? File.ReadAllBytes(content.FilePath!)));
    }

    public Task<IAudioRecording> RecordAsync(string filePath, AudioRecorderOptions options, Action interrupted)
    {
        // Fails here for a folder that doesn't exist, as on a watch.
        File.WriteAllBytes(filePath, []);
        logger.LogInformation("Records");
        return Task.FromResult<IAudioRecording>(new Recording(watch.Clock, filePath));
    }

    private sealed class Track(ISimulatedWatch watch, ILogger logger, IAudioTrackListener listener, double duration) : IAudioTrack
    {
        private readonly Lock _lock = new();
        private AudioSettings _settings = new(1, 0, 1, false);
        private double _position;
        private long _since;
        private IDisposable? _playing;

        public double Duration => duration;

        public double Position
        {
            get
            {
                lock (_lock)
                {
                    return Read();
                }
            }
        }

        public void Apply(AudioSettings settings)
        {
            lock (_lock)
            {
                GoTo(Read());
                _settings = settings;
            }
        }

        public void Play()
        {
            logger.LogInformation("Plays a sound of {Duration:F1} s", duration);
            lock (_lock)
            {
                GoTo(_position);
                _playing ??= watch.Every(Interval, Tick);
            }
        }

        public void Pause()
        {
            lock (_lock)
            {
                GoTo(Read());
                Halt();
            }
        }

        public void Seek(double position)
        {
            lock (_lock)
            {
                GoTo(position);
            }
        }

        public void Dispose()
        {
            lock (_lock)
            {
                Halt();
            }
        }

        private void Tick()
        {
            lock (_lock)
            {
                if (_playing is null || Read() < duration)
                {
                    return;
                }

                GoTo(0);
                if (_settings.Loop)
                {
                    return;
                }

                Halt();
            }

            listener.OnEnded();
        }

        private double Read()
        {
            return _playing is null
                ? _position
                : Math.Min(duration, _position + watch.Clock.GetElapsedTime(_since).TotalSeconds * _settings.Speed);
        }

        private void GoTo(double position)
        {
            _position = position;
            _since = watch.Clock.GetTimestamp();
        }

        private void Halt()
        {
            _playing?.Dispose();
            _playing = null;
        }
    }

    private sealed class Recording(TimeProvider clock, string filePath) : IAudioRecording
    {
        private readonly long _start = clock.GetTimestamp();

        public Task StopAsync()
        {
            return File.WriteAllBytesAsync(filePath, SilentWave.Create(clock.GetElapsedTime(_start)));
        }
    }

    // The smallest format there is, 8,000 bytes a second.
    private static class SilentWave
    {
        private const int HeaderLength = 44;
        private const int BytesPerSecond = 8_000;
        private const byte Silence = 0x80;

        // Of a sound that isn't a WAV file it guesses from the size, as if it had 128 kbit/s.
        private const double GuessedBytesPerSecond = 16_000;

        public static byte[] Create(TimeSpan duration)
        {
            var length = (int)(duration.TotalSeconds * BytesPerSecond);
            var file = new byte[HeaderLength + length];
            file.AsSpan(HeaderLength).Fill(Silence);
            "RIFF"u8.CopyTo(file);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(4), file.Length - 8);
            "WAVEfmt "u8.CopyTo(file.AsSpan(8));
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(16), 16);
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(20), 1);
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(22), 1);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(24), BytesPerSecond);
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(28), BytesPerSecond);
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(32), 1);
            BinaryPrimitives.WriteInt16LittleEndian(file.AsSpan(34), 8);
            "data"u8.CopyTo(file.AsSpan(36));
            BinaryPrimitives.WriteInt32LittleEndian(file.AsSpan(40), length);
            return file;
        }

        public static double ReadDuration(ReadOnlySpan<byte> file)
        {
            if (file.Length < HeaderLength || !file.StartsWith("RIFF"u8) || !file[8..].StartsWith("WAVE"u8))
            {
                return file.Length / GuessedBytesPerSecond;
            }

            var bytesPerSecond = GuessedBytesPerSecond;
            var chunk = file[12..];
            while (chunk.Length >= 8)
            {
                var length = BinaryPrimitives.ReadUInt32LittleEndian(chunk[4..]);
                if (chunk.StartsWith("fmt "u8) && chunk.Length >= 20)
                {
                    bytesPerSecond = Math.Max(1, BinaryPrimitives.ReadUInt32LittleEndian(chunk[16..]));
                }
                else if (chunk.StartsWith("data"u8))
                {
                    return Math.Min(length, chunk.Length - 8) / bytesPerSecond;
                }

                // Chunks begin at even places.
                var next = 8 + length + length % 2;
                chunk = next < chunk.Length ? chunk[(int)next..] : [];
            }

            return 0;
        }
    }
}
