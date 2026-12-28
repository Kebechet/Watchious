using Android.Media;

namespace Watchious.Audio.WearOS;

internal sealed class AndroidTrack : IAudioTrack
{
    private readonly MediaPlayer _player = new();
    private readonly IAudioTrackListener _listener;
    private readonly AudioFocus _focus;
    // Android calls on the main thread, also while another thread disposes this. The listener is always called without the lock.
    private readonly Lock _lock = new();
    private double _speed = 1;
    private double _playerSpeed = 1;
    private bool _isReleased;

    public AndroidTrack(AudioContent content, OtherAudio otherAudio, IAudioTrackListener listener)
    {
        _listener = listener;
        using var attributes = new AudioAttributes.Builder().SetUsage(AudioUsageKind.Media)!.Build()!;
        _focus = new AudioFocus(attributes, otherAudio switch
        {
            OtherAudio.GetsQuieter => Android.Media.AudioFocus.GainTransientMayDuck,
            OtherAudio.Pauses => Android.Media.AudioFocus.GainTransient,
            _ => Android.Media.AudioFocus.None,
        }, OnFocusLost);
        try
        {
            _player.SetAudioAttributes(attributes);
            if (content.Bytes is null)
            {
                _player.SetDataSource(content.FilePath);
            }
            else
            {
                _player.SetDataSource(new Content(content.Bytes));
            }

            _player.Prepare();
        }
        catch (Exception exception) when (exception is Java.Lang.RuntimeException or Java.IO.IOException)
        {
            _player.Release();
            throw new FailedToLoadAudioException("The watch can't play this sound.", exception);
        }

        _player.Completion += OnCompletion;
        _player.Error += OnError;
        // A sound whose length Android can't tell has -1.
        Duration = Math.Max(0, _player.Duration) / 1000d;
    }

    public double Duration { get; }

    public double Position => _player.CurrentPosition / 1000d;

    public void Apply(AudioSettings settings)
    {
        lock (_lock)
        {
            _player.SetVolume(
                (float)(settings.Volume * Math.Min(1, 1 - settings.Balance)), (float)(settings.Volume * Math.Min(1, 1 + settings.Balance)));
            _player.Looping = settings.Loop;
            _speed = settings.Speed;
            if (_player.IsPlaying)
            {
                ApplySpeed();
            }
        }
    }

    public void Play()
    {
        lock (_lock)
        {
            // Also when Android refuses, as it does while the app is off the screen: a beep over the music is better than none.
            _focus.Request();
            _player.Start();
            ApplySpeed();
        }
    }

    public void Pause()
    {
        lock (_lock)
        {
            _player.Pause();
            _focus.Abandon();
        }
    }

    public void Seek(double position)
    {
        lock (_lock)
        {
            _player.SeekTo((int)(position * 1000));
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _isReleased = true;
            _player.Completion -= OnCompletion;
            _player.Error -= OnError;
            _focus.Abandon();
            _player.Release();
        }
    }

    private void OnCompletion(object? sender, EventArgs e)
    {
        lock (_lock)
        {
            // Or played again since then.
            if (_isReleased || _player.IsPlaying)
            {
                return;
            }

            _player.SeekTo(0);
            _focus.Abandon();
        }

        _listener.OnEnded();
    }

    private void OnError(object? sender, MediaPlayer.ErrorEventArgs e)
    {
        // Android raises Completion too for an error that nobody handled.
        e.Handled = true;
        lock (_lock)
        {
            _focus.Abandon();
        }

        _listener.OnInterrupted($"Android's player failed ({e.What}).");
    }

    private void OnFocusLost()
    {
        lock (_lock)
        {
            if (_isReleased || !_player.IsPlaying)
            {
                return;
            }

            _player.Pause();
        }

        _listener.OnInterrupted("Another app plays.");
    }

    // While it plays, as Android starts a paused player whose speed is set.
    private void ApplySpeed()
    {
        if (_speed == _playerSpeed)
        {
            return;
        }

        using var parameters = new PlaybackParams();
        _player.PlaybackParams = parameters.SetSpeed((float)_speed)!;
        _playerSpeed = _speed;
    }

    // Nobody disposes it: Android closes it after the player is released, and calling a disposed object ends the app.
    private sealed class Content(byte[] bytes) : MediaDataSource
    {
        public override long Size => bytes.Length;

        public override int ReadAt(long position, byte[]? buffer, int offset, int size)
        {
            const int End = -1;
            if (position >= bytes.Length)
            {
                return End;
            }

            var count = (int)Math.Min(size, bytes.Length - position);
            Array.Copy(bytes, position, buffer!, offset, count);
            return count;
        }

        public override void Close()
        {
        }
    }
}
