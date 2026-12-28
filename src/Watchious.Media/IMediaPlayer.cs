namespace Watchious.Media;

/// <summary>Plays music and podcasts to headphones, also with the screen off, in the shape of MAUI's MediaElement with a queue.</summary>
/// <remarks>
/// <code>
/// Media.SetQueue(episodes.Select(episode => new MediaItem(MediaSource.FromUri(episode.Url)) { Title = episode.Title }));
/// Media.SkipInterval = TimeSpan.FromSeconds(30);
/// Media.Play();
/// </code>
/// The app has one, which goes on when its page is left and when the app isn't on the screen any more. The watch's media controls and
/// the buttons of headphones turn it too, so a page shows what CurrentState and the events say, not what it asked for.
/// For a beep or another short sound there is Kebechet.Watchious.Audio.
/// </remarks>
public interface IMediaPlayer
{
    /// <summary>What it does.</summary>
    MediaPlayerState CurrentState { get; }

    /// <summary>What it plays, one after the other.</summary>
    IReadOnlyList<MediaItem> Queue { get; }

    /// <summary>The current item's place in Queue, or -1 without one.</summary>
    int CurrentIndex { get; }

    /// <summary>The item that plays, or that Play begins.</summary>
    MediaItem? CurrentItem { get; }

    /// <summary>Where in the current item it is.</summary>
    TimeSpan Position { get; }

    /// <summary>How long the current item is. Null until the watch has opened it, and for a stream without an end.</summary>
    TimeSpan? Duration { get; }

    /// <summary>How fast, from 0.5 to 2, at the same pitch. 1 at first.</summary>
    double Speed { get; set; }

    /// <summary>Whether the queue begins again after its last item.</summary>
    bool ShouldLoopPlayback { get; set; }

    /// <summary>
    /// How far headphones and the watch's media controls go on and back, as fits a podcast. Null, as at first, for the next and the
    /// previous item, as fits music.
    /// </summary>
    TimeSpan? SkipInterval { get; set; }

    /// <summary>Stops what plays, and waits with these items for Play.</summary>
    /// <param name="items">The new queue. Empty, it frees what the player held.</param>
    /// <param name="startIndex">The item to begin with.</param>
    /// <param name="startPosition">Where to begin in it, such as where the user stopped yesterday.</param>
    /// <exception cref="ArgumentOutOfRangeException">There is no such item, or the position is negative.</exception>
    void SetQueue(IEnumerable<MediaItem> items, int startIndex = 0, TimeSpan startPosition = default);

    /// <summary>Plays from Position. Without headphones the watch first asks for them.</summary>
    /// <remarks>
    /// ⚠️ Call it while the app is on the screen, as in a button's OnClick. When the user connects no headphones, or the watch doesn't let
    /// the app play, CurrentState is Paused again.
    /// </remarks>
    /// <exception cref="InvalidOperationException">The queue is empty.</exception>
    void Play();

    /// <summary>Stays at Position, from where Play goes on.</summary>
    void Pause();

    /// <summary>Ends it, and goes back to the current item's beginning. The watch's media controls disappear.</summary>
    void Stop();

    /// <summary>Goes to a place in the current item, also while it plays.</summary>
    /// <param name="position">From the item's beginning.</param>
    void SeekTo(TimeSpan position);

    /// <summary>Goes to the next item. After the last one it does nothing, unless ShouldLoopPlayback is set.</summary>
    void SkipToNext();

    /// <summary>Goes to the previous item, or, more than three seconds into the current one, back to its beginning.</summary>
    void SkipToPrevious();

    /// <summary>CurrentState has changed. Raised on any thread. Subscribers unsubscribe when they are disposed.</summary>
    event EventHandler? StateChanged;

    /// <summary>
    /// Position or Duration has changed: each second while it plays, and after each jump. Raised on any thread. Subscribers
    /// unsubscribe when they are disposed.
    /// </summary>
    event EventHandler? PositionChanged;

    /// <summary>CurrentItem has changed. Raised on any thread. Subscribers unsubscribe when they are disposed.</summary>
    event EventHandler? CurrentItemChanged;

    /// <summary>
    /// The queue's last item has played to its end, not raised for Stop. The queue is at its beginning again. Raised on any thread.
    /// Subscribers unsubscribe when they are disposed.
    /// </summary>
    event EventHandler? MediaEnded;

    /// <summary>
    /// The current item can't be played, as without a network. Play tries it again. Raised on any thread. Subscribers unsubscribe
    /// when they are disposed.
    /// </summary>
    event EventHandler<MediaFailedEventArgs>? MediaFailed;
}
