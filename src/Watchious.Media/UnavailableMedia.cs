using Watchious.Essentials;

namespace Watchious.Media;

// Without a watch, not even a simulated one.
internal sealed class UnavailableMedia : IMediaBackend
{
    public void Start(IMediaListener listener)
    {
    }

    public void SetQueue(int request, IReadOnlyList<MediaItem> items, int index, TimeSpan position)
    {
    }

    public void Play()
    {
        throw new FeatureNotSupportedException("Only a watch, the preview and live mode play media.");
    }

    public void Pause()
    {
    }

    public void Stop()
    {
    }

    public void SeekTo(int request, int index, TimeSpan position)
    {
    }

    public void Apply(MediaSettings settings)
    {
    }

    public void Release()
    {
    }
}
