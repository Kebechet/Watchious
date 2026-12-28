using Android.App;
using Watchious.Media.Native;

namespace Watchious.Media.WearOS;

// Media3's ExoPlayer and media session through the module's Java API (platforms/WearOS/media).
internal sealed class AndroidMedia : IMediaBackend
{
    private WatchiousMediaPlayer? _player;

    public void Start(IMediaListener listener)
    {
        _player = new WatchiousMediaPlayer(Application.Context, new Listener(listener));
    }

    public void SetQueue(int queue, IReadOnlyList<MediaItem> items, int index, TimeSpan position)
    {
        _player!.SetQueue(
            queue,
            [.. items.Select(item => GetAddress(item.Source))],
            [.. items.Select(item => item.Title!)],
            [.. items.Select(item => item.Artist!)],
            [.. items.Select(item => item.Artwork is null ? null! : GetAddress(item.Artwork))],
            index,
            (long)position.TotalMilliseconds);
    }

    public void Play()
    {
        _player!.Play();
    }

    public void Pause()
    {
        _player!.Pause();
    }

    public void Stop()
    {
        _player!.Stop();
    }

    public void SeekTo(int index, TimeSpan position)
    {
        _player!.SeekTo(index, (long)position.TotalMilliseconds);
    }

    public void Apply(MediaSettings settings)
    {
        _player!.Apply((float)settings.Speed, settings.IsLooping, (long)(settings.SkipInterval?.TotalMilliseconds ?? 0));
    }

    public void Release()
    {
        _player!.Release();
    }

    internal static string GetAddress(MediaSource source)
    {
        return source.Kind switch
        {
            MediaSourceKind.File => new Uri(source.Value).AbsoluteUri,
            MediaSourceKind.Resource => "asset:///" + string.Join('/', source.Value.Split('/').Select(Uri.EscapeDataString)),
            _ => source.Value,
        };
    }

    private sealed class Listener(IMediaListener listener) : Java.Lang.Object, WatchiousMediaPlayer.IListener
    {
        public void OnChanged(int queue, int state, int index, long position, long duration)
        {
            listener.OnChanged(queue, new MediaReading(
                (MediaPlayerState)state, index, TimeSpan.FromMilliseconds(position), duration < 0 ? null : TimeSpan.FromMilliseconds(duration)));
        }

        public void OnEnded(int queue)
        {
            listener.OnEnded(queue);
        }

        public void OnFailed(int queue, string message)
        {
            listener.OnFailed(queue, message);
        }

        public void OnRefused(int queue, string reason)
        {
            listener.OnRefused(queue, reason);
        }
    }
}
