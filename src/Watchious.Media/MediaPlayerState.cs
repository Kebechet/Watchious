namespace Watchious.Media;

// The numbers are in WatchiousMediaPlayer.java and Media.swift too.
/// <summary>What an IMediaPlayer does.</summary>
public enum MediaPlayerState
{
    /// <summary>The queue is empty.</summary>
    None = 0,

    /// <summary>It should play, and the watch gets ready for it.</summary>
    Opening = 1,

    /// <summary>It should play, and waits for more from the network.</summary>
    Buffering = 2,

    /// <summary>It plays.</summary>
    Playing = 3,

    /// <summary>It waits at its position for Play.</summary>
    Paused = 4,

    /// <summary>There is a queue, which hasn't begun, has ended or was stopped.</summary>
    Stopped = 5,

    /// <summary>The current item can't be played. Play tries it again.</summary>
    Failed = 6,
}
