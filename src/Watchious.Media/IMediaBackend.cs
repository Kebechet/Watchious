namespace Watchious.Media;

// The watch's player. A call doesn't wait for what it does, which the listener hears.
internal interface IMediaBackend
{
    // Once, before everything else.
    void Start(IMediaListener listener);

    // Stops what plays, and waits for Play. The number comes back with everything that the listener hears about this queue.
    void SetQueue(int queue, IReadOnlyList<MediaItem> items, int index, TimeSpan position);

    void Play();

    void Pause();

    // Back at the current item's beginning.
    void Stop();

    void SeekTo(int index, TimeSpan position);

    void Apply(MediaSettings settings);

    void Release();
}

internal sealed record MediaSettings(double Speed, bool IsLooping, TimeSpan? SkipInterval);

// Duration is null while the watch doesn't know it, and for a stream without an end.
internal sealed record MediaReading(MediaPlayerState State, int Index, TimeSpan Position, TimeSpan? Duration);

// On any thread.
internal interface IMediaListener
{
    void OnChanged(int queue, MediaReading reading);

    // The last item has played to its end, and the queue is stopped at its beginning.
    void OnEnded(int queue);

    void OnFailed(int queue, string message);

    // The watch didn't let it play, and paused it.
    void OnRefused(int queue, string reason);
}
