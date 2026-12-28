using Watchious.Essentials;

namespace Watchious.Media;

/// <summary>Where a sound or a picture comes from, for a MediaItem.</summary>
public sealed record MediaSource
{
    private MediaSource(MediaSourceKind kind, string value)
    {
        Kind = kind;
        Value = value;
    }

    internal MediaSourceKind Kind { get; }

    // The address, the file's full path, or its path in Resources/Raw.
    internal string Value { get; }

    /// <summary>From the network: a file, or a stream such as a radio station's (HLS).</summary>
    /// <remarks>
    /// ⚠️ Only https: both watches block plain http unless the app allows it itself. A long file is better downloaded before, while the
    /// watch charges. A stream takes much more of the battery, and stops where there is no network.
    /// </remarks>
    /// <param name="uri">The full address.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentException">It isn't a full http or https address.</exception>
    public static MediaSource FromUri(string uri)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(uri);
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var address) || (address.Scheme != Uri.UriSchemeHttps && address.Scheme != Uri.UriSchemeHttp))
        {
            throw new ArgumentException($"'{uri}' isn't a full http or https address.", nameof(uri));
        }

        return new MediaSource(MediaSourceKind.Uri, address.AbsoluteUri);
    }

    /// <summary>From a file that the app downloaded or recorded, such as one in IFileSystem.AppDataDirectory.</summary>
    /// <param name="path">The full path.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentException">It isn't a full path.</exception>
    public static MediaSource FromFile(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        if (!Path.IsPathFullyQualified(path))
        {
            throw new ArgumentException($"'{path}' isn't a full path. A file of the app's Resources/Raw folder comes from MediaSource.FromResource.", nameof(path));
        }

        return new MediaSource(MediaSourceKind.File, path);
    }

    /// <summary>From a file of the app's Resources/Raw folder.</summary>
    /// <param name="path">The file's path in that folder.</param>
    /// <returns>The source.</returns>
    /// <exception cref="ArgumentException">It isn't a path in that folder.</exception>
    public static MediaSource FromResource(string path)
    {
        return new MediaSource(MediaSourceKind.Resource, AppPackageFile.GetPath(path));
    }
}

internal enum MediaSourceKind
{
    Uri,
    File,
    Resource,
}
