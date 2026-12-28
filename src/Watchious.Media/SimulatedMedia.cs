using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Media;

// The preview and live mode are silent and load nothing: they write what a watch would play. Each item takes three minutes.
internal sealed class SimulatedMedia(ISimulatedWatch watch, ILogger logger) : IMediaBackend
{
    public static readonly TimeSpan ItemDuration = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(100);

    private readonly Lock _lock = new();
    private IMediaListener? _listener;
    private IReadOnlyList<MediaItem> _items = [];
    private int _request;
    private MediaSettings _settings = new(1, false, null);
    private MediaPlayerState _state;
    private int _index;
    private TimeSpan _position;
    private long _since;
    private IDisposable? _playing;

    public void Start(IMediaListener listener)
    {
        _listener = listener;
    }

    public void SetQueue(int request, IReadOnlyList<MediaItem> items, int index, TimeSpan position)
    {
        lock (_lock)
        {
            Halt(MediaPlayerState.Stopped);
            (_request, _items) = (request, items);
            GoTo(index, position);
        }
    }

    public void Play()
    {
        lock (_lock)
        {
            if (_state == MediaPlayerState.Playing)
            {
                return;
            }

            GoTo(_index, _position);
            _state = MediaPlayerState.Playing;
            _playing = watch.Every(Interval, Tick);
            WriteItem();
        }

        Tell();
    }

    public void Pause()
    {
        lock (_lock)
        {
            if (_state == MediaPlayerState.Playing)
            {
                Halt(MediaPlayerState.Paused);
            }
        }

        Tell();
    }

    public void Stop()
    {
        lock (_lock)
        {
            Halt(MediaPlayerState.Stopped);
            GoTo(_index, TimeSpan.Zero);
        }

        Tell();
    }

    public void SeekTo(int request, int index, TimeSpan position)
    {
        lock (_lock)
        {
            _request = Math.Max(_request, request);
            var isNew = index != _index;
            GoTo(index, position < ItemDuration ? position : ItemDuration);
            if (isNew && _state == MediaPlayerState.Playing)
            {
                WriteItem();
            }
        }

        Tell();
    }

    public void Apply(MediaSettings settings)
    {
        lock (_lock)
        {
            GoTo(_index, ReadPosition());
            _settings = settings;
        }
    }

    public void Release()
    {
        lock (_lock)
        {
            Halt(MediaPlayerState.Stopped);
        }
    }

    private void Tick()
    {
        int? ended = null;
        lock (_lock)
        {
            if (_playing is null || ReadPosition() < ItemDuration)
            {
                return;
            }

            if (_index + 1 < _items.Count || _settings.IsLooping)
            {
                GoTo((_index + 1) % _items.Count, TimeSpan.Zero);
                WriteItem();
            }
            else
            {
                Halt(MediaPlayerState.Stopped);
                GoTo(0, TimeSpan.Zero);
                ended = _request;
            }
        }

        if (ended is null)
        {
            Tell();
        }
        else
        {
            _listener!.OnEnded(ended.Value);
        }
    }

    private void Tell()
    {
        int request;
        MediaReading reading;
        lock (_lock)
        {
            if (_items.Count == 0)
            {
                return;
            }

            request = _request;
            reading = new MediaReading(_state, _index, ReadPosition(), _state == MediaPlayerState.Stopped ? null : ItemDuration);
        }

        _listener!.OnChanged(request, reading);
    }

    private void WriteItem()
    {
        var item = _items[_index];
        logger.LogInformation("Plays {Title}", item.Title is null ? item.Source.Value : $"\"{item.Title}\"");
    }

    private TimeSpan ReadPosition()
    {
        return _state == MediaPlayerState.Playing ? _position + watch.Clock.GetElapsedTime(_since) * _settings.Speed : _position;
    }

    private void GoTo(int index, TimeSpan position)
    {
        _index = index;
        _position = position;
        _since = watch.Clock.GetTimestamp();
    }

    private void Halt(MediaPlayerState state)
    {
        _position = ReadPosition();
        _state = state;
        _playing?.Dispose();
        _playing = null;
    }
}
