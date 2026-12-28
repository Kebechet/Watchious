namespace Watchious.Media;

/// <summary>One song or episode of an IMediaPlayer's queue.</summary>
/// <remarks>
/// <code>
/// new MediaItem(MediaSource.FromUri(episode.Url)) { Title = episode.Title, Artist = podcast.Name }
/// </code>
/// </remarks>
/// <param name="Source">The sound.</param>
public sealed record MediaItem(MediaSource Source)
{
    /// <summary>What the watch's media controls show, and headphones with a display. Without it they show the app's name.</summary>
    public string? Title { get; init; }

    /// <summary>The second line, such as the band or the podcast.</summary>
    public string? Artist { get; init; }

    /// <summary>The picture for the media controls, a PNG or JPEG file. A square one looks best.</summary>
    public MediaSource? Artwork { get; init; }
}
