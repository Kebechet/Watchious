using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Audio;

internal sealed class AudioPlayer(WatchEvents events, ILogger logger) : IAudioPlayer, IAudioTrackListener
{
    private const double SlowestSpeed = 0.5;
    private const double FastestSpeed = 2;

    private readonly Lock _lock = new();
    private AudioSettings _settings = new(Volume: 1, Balance: 0, Speed: 1, Loop: false);
    private IAudioTrack? _track;
    private TaskCompletionSource? _playing;
    private bool _isDisposed;

    public event EventHandler? PlaybackEnded;

    public event EventHandler? Interrupted;

    public double Duration { get; private set; }

    public double CurrentPosition
    {
        get
        {
            lock (_lock)
            {
                return _isDisposed ? 0 : _track!.Position;
            }
        }
    }

    public double Volume
    {
        get => _settings.Volume;
        set => Apply(_settings with { Volume = Clamp(value, 0, 1) });
    }

    public double Balance
    {
        get => _settings.Balance;
        set => Apply(_settings with { Balance = Clamp(value, -1, 1) });
    }

    public double Speed
    {
        get => _settings.Speed;
        set => Apply(_settings with { Speed = Clamp(value, SlowestSpeed, FastestSpeed) });
    }

    public bool Loop
    {
        get => _settings.Loop;
        set => Apply(_settings with { Loop = value });
    }

    public bool IsPlaying => _playing is not null;

    // Once, before anybody has the player.
    public void Begin(IAudioTrack track)
    {
        _track = track;
        Duration = track.Duration;
    }

    public void Play()
    {
        Start();
    }

    public async Task PlayAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var playing = Start();
        try
        {
            await playing.WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Stop(playing);
            throw;
        }
    }

    public void Pause()
    {
        Halt(isBackAtTheBeginning: false);
    }

    public void Stop()
    {
        Halt(isBackAtTheBeginning: true);
    }

    public void Seek(double position)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            _track!.Seek(Clamp(position, 0, Duration));
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            End();
            _track!.Dispose();
        }
    }

    void IAudioTrackListener.OnEnded()
    {
        if (EndAlone())
        {
            events.Raise(PlaybackEnded, this);
        }
    }

    void IAudioTrackListener.OnInterrupted(string reason)
    {
        if (EndAlone())
        {
            logger.LogInformation("The watch paused a sound: {Reason}", reason);
            events.Raise(Interrupted, this);
        }
    }

    private static double Clamp(double value, double lowest, double highest)
    {
        if (double.IsNaN(value))
        {
            throw new ArgumentOutOfRangeException(nameof(value), "It isn't a number.");
        }

        return Math.Clamp(value, lowest, highest);
    }

    private Task Start()
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (IsPlaying)
            {
                End();
                _track!.Seek(0);
            }

            _playing = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            _track!.Play();
            return _playing.Task;
        }
    }

    private void Halt(bool isBackAtTheBeginning)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            if (IsPlaying)
            {
                End();
                _track!.Pause();
            }

            if (isBackAtTheBeginning)
            {
                _track!.Seek(0);
            }
        }
    }

    // What PlayAsync started, unless something else plays by now.
    private void Stop(Task playing)
    {
        lock (_lock)
        {
            if (!_isDisposed && _playing?.Task == playing)
            {
                End();
                _track!.Pause();
                _track.Seek(0);
            }
        }
    }

    private void Apply(AudioSettings settings)
    {
        lock (_lock)
        {
            ObjectDisposedException.ThrowIf(_isDisposed, this);
            _settings = settings;
            _track!.Apply(settings);
        }
    }

    private bool EndAlone()
    {
        lock (_lock)
        {
            var wasPlaying = IsPlaying;
            End();
            return wasPlaying;
        }
    }

    private void End()
    {
        var playing = _playing;
        // First, because whoever waits reads IsPlaying as soon as the wait ends, without the lock.
        _playing = null;
        playing?.TrySetResult();
    }
}
