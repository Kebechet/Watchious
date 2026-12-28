using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Media;

// Keeps what the watch's player last told, so that a page reads it without asking the watch, and counts the position on from there.
internal sealed class MediaPlayer : IMediaPlayer, IMediaListener, IDisposable
{
    private const double SlowestSpeed = 0.5;
    private const double FastestSpeed = 2;

    private static readonly TimeSpan PositionInterval = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PreviousLimit = TimeSpan.FromSeconds(3);
    private static readonly MediaReading Empty = new(MediaPlayerState.None, -1, TimeSpan.Zero, null);

    private readonly Lock _lock = new();
    private readonly IMediaBackend _backend;
    private readonly WatchEvents _events;
    private readonly TimeProvider _clock;
    private readonly ILogger _logger;
    private readonly ITimer _timer;
    private EventHandler? _positionChanged;
    private IReadOnlyList<MediaItem> _queue = [];
    // The number of the last queue or jump (IMediaBackend).
    private int _request;
    private MediaSettings _settings = new(Speed: 1, IsLooping: false, SkipInterval: null);
    private MediaReading _reading = Empty;
    // When _reading was true.
    private long _since;
    private bool _isTicking;

    public MediaPlayer(IMediaBackend backend, WatchEvents events, TimeProvider clock, ILogger logger)
    {
        _backend = backend;
        _events = events;
        _clock = clock;
        _logger = logger;
        _timer = clock.CreateTimer(_ => RaisePositionChanged(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        backend.Start(this);
    }

    public event EventHandler? StateChanged;

    // The watch only wakes up each second while somebody shows the position.
    public event EventHandler? PositionChanged
    {
        add
        {
            lock (_lock)
            {
                _positionChanged += value;
                UpdateTimer();
            }
        }

        remove
        {
            lock (_lock)
            {
                _positionChanged -= value;
                UpdateTimer();
            }
        }
    }

    public event EventHandler? CurrentItemChanged;

    public event EventHandler? MediaEnded;

    public event EventHandler<MediaFailedEventArgs>? MediaFailed;

    public MediaPlayerState CurrentState => _reading.State;

    public IReadOnlyList<MediaItem> Queue => _queue;

    public int CurrentIndex => _reading.Index;

    public MediaItem? CurrentItem
    {
        get
        {
            lock (_lock)
            {
                return _reading.Index < 0 ? null : _queue[_reading.Index];
            }
        }
    }

    public TimeSpan Position
    {
        get
        {
            lock (_lock)
            {
                return ReadPosition();
            }
        }
    }

    public TimeSpan? Duration => _reading.Duration;

    public double Speed
    {
        get => _settings.Speed;
        set
        {
            if (double.IsNaN(value))
            {
                throw new ArgumentOutOfRangeException(nameof(value), "It isn't a number.");
            }

            Apply(settings => settings with { Speed = Math.Clamp(value, SlowestSpeed, FastestSpeed) });
        }
    }

    public bool ShouldLoopPlayback
    {
        get => _settings.IsLooping;
        set => Apply(settings => settings with { IsLooping = value });
    }

    public TimeSpan? SkipInterval
    {
        get => _settings.SkipInterval;
        set
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The interval must be positive, or null for the next and the previous item.");
            }

            Apply(settings => settings with { SkipInterval = value });
        }
    }

    public void SetQueue(IEnumerable<MediaItem> items, int startIndex = 0, TimeSpan startPosition = default)
    {
        ArgumentNullException.ThrowIfNull(items);
        MediaItem[] queue = [.. items];
        ArgumentOutOfRangeException.ThrowIfNegative(startIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(startIndex, Math.Max(0, queue.Length - 1));
        ArgumentOutOfRangeException.ThrowIfLessThan(startPosition, TimeSpan.Zero);

        int request;
        MediaReading before;
        lock (_lock)
        {
            request = ++_request;
            before = _reading;
            _queue = queue;
            Keep(queue.Length == 0 ? Empty : new MediaReading(MediaPlayerState.Stopped, startIndex, startPosition, null));
        }

        _backend.SetQueue(request, queue, startIndex, startPosition);
        RaiseChanges(before, isNewItem: true);
    }

    public void Play()
    {
        if (_queue.Count == 0)
        {
            throw new InvalidOperationException("There is nothing to play. IMediaPlayer.SetQueue comes first.");
        }

        _backend.Play();
    }

    public void Pause()
    {
        _backend.Pause();
    }

    public void Stop()
    {
        _backend.Stop();
    }

    public void SeekTo(TimeSpan position)
    {
        GoTo(CurrentIndex, position);
    }

    public void SkipToNext()
    {
        var next = CurrentIndex + 1;
        if (next < _queue.Count)
        {
            GoTo(next, TimeSpan.Zero);
        }
        else if (ShouldLoopPlayback)
        {
            GoTo(0, TimeSpan.Zero);
        }
    }

    public void SkipToPrevious()
    {
        var index = CurrentIndex;
        if (Position <= PreviousLimit)
        {
            index = index > 0 ? index - 1 : ShouldLoopPlayback ? _queue.Count - 1 : index;
        }

        GoTo(index, TimeSpan.Zero);
    }

    public void Dispose()
    {
        _timer.Dispose();
        _backend.Release();
    }

    void IMediaListener.OnChanged(int request, MediaReading reading)
    {
        Update(request, _ => reading);
    }

    void IMediaListener.OnEnded(int request)
    {
        if (Update(request, _ => new MediaReading(MediaPlayerState.Stopped, 0, TimeSpan.Zero, null)))
        {
            _events.Raise(MediaEnded, this);
        }
    }

    void IMediaListener.OnFailed(int request, string message)
    {
        if (Update(request, reading => reading with { State = MediaPlayerState.Failed, Position = ReadPosition() }))
        {
            _logger.LogWarning("The watch can't play {Title}: {Message}", CurrentItem?.Title ?? "an item without a title", message);
            _events.Raise(MediaFailed, this, new MediaFailedEventArgs(message));
        }
    }

    void IMediaListener.OnRefused(int request, string reason)
    {
        if (request == _request)
        {
            _logger.LogWarning("The watch paused the app's media: {Reason}", reason);
        }
    }

    // At once, so that a second tap on "next" doesn't go to the same item again.
    private void GoTo(int index, TimeSpan position)
    {
        if (_queue.Count == 0)
        {
            return;
        }

        if (position < TimeSpan.Zero)
        {
            position = TimeSpan.Zero;
        }

        int request;
        MediaReading before;
        lock (_lock)
        {
            request = ++_request;
            before = _reading;
            Keep(before with { Index = index, Position = position, Duration = index == before.Index ? before.Duration : null });
        }

        _backend.SeekTo(request, index, position);
        RaiseChanges(before, isNewItem: index != before.Index);
    }

    private void Apply(Func<MediaSettings, MediaSettings> change)
    {
        MediaSettings settings;
        lock (_lock)
        {
            // Until now it went at the old speed.
            Keep(_reading with { Position = ReadPosition() });
            settings = change(_settings);
            _settings = settings;
        }

        _backend.Apply(settings);
    }

    // False for what the watch told before it knew of the last queue or jump.
    private bool Update(int request, Func<MediaReading, MediaReading> change)
    {
        MediaReading before;
        MediaReading after;
        lock (_lock)
        {
            if (request != _request)
            {
                return false;
            }

            before = _reading;
            after = change(before);
            Keep(after);
        }

        RaiseChanges(before, isNewItem: after.Index != before.Index);
        return true;
    }

    private void Keep(MediaReading reading)
    {
        _reading = reading;
        _since = _clock.GetTimestamp();
        UpdateTimer();
    }

    // Outside of the lock, as the app's handlers may call the player.
    private void RaiseChanges(MediaReading before, bool isNewItem)
    {
        if (isNewItem)
        {
            _events.Raise(CurrentItemChanged, this);
        }

        if (CurrentState != before.State)
        {
            _events.Raise(StateChanged, this);
        }

        RaisePositionChanged();
    }

    private TimeSpan ReadPosition()
    {
        if (_reading.State != MediaPlayerState.Playing)
        {
            return _reading.Position;
        }

        var position = _reading.Position + _clock.GetElapsedTime(_since) * _settings.Speed;
        return _reading.Duration is not null && position > _reading.Duration.Value ? _reading.Duration.Value : position;
    }

    private void UpdateTimer()
    {
        var isNeeded = _reading.State == MediaPlayerState.Playing && _positionChanged is not null;
        if (isNeeded != _isTicking)
        {
            _isTicking = isNeeded;
            var interval = isNeeded ? PositionInterval : Timeout.InfiniteTimeSpan;
            _timer.Change(interval, interval);
        }
    }

    private void RaisePositionChanged()
    {
        _events.Raise(_positionChanged, this, nameof(PositionChanged));
    }
}
