using System.Globalization;
using Watchious.Media;

namespace Watchious.Core.Tests;

// The watch's player, which says only what a test tells it to.
internal sealed class FakeMediaBackend : IMediaBackend
{
    public List<string> Calls { get; } = [];

    public int Request { get; private set; }

    public MediaSettings? Settings { get; private set; }

    public IMediaListener Listener { get; private set; } = null!;

    public void Start(IMediaListener listener)
    {
        Listener = listener;
    }

    public void SetQueue(int request, IReadOnlyList<MediaItem> items, int index, TimeSpan position)
    {
        Request = request;
        Calls.Add($"queue of {items.Count} at {index}, {Write(position)}");
    }

    public void Play()
    {
        Calls.Add("play");
    }

    public void Pause()
    {
        Calls.Add("pause");
    }

    public void Stop()
    {
        Calls.Add("stop");
    }

    public void SeekTo(int request, int index, TimeSpan position)
    {
        Request = request;
        Calls.Add($"seek {index}, {Write(position)}");
    }

    public void Apply(MediaSettings settings)
    {
        Settings = settings;
    }

    public void Release()
    {
        Calls.Add("release");
    }

    public void Tell(MediaPlayerState state, int index = 0, double seconds = 0, double? duration = 180, int? request = null)
    {
        Listener.OnChanged(
            request ?? Request, new MediaReading(state, index, TimeSpan.FromSeconds(seconds), duration is null ? null : TimeSpan.FromSeconds(duration.Value)));
    }

    private static string Write(TimeSpan position)
    {
        return position.TotalSeconds.ToString(CultureInfo.InvariantCulture) + " s";
    }
}
