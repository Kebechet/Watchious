namespace Watchious.Controls;

/// <summary>
/// An <see cref="Image"/>'s Source for a picture that the page has as bytes, such as a QR code that it drew or a picture that needs the
/// user's sign-in to download: MAUI's ImageSource.FromStream.
/// </summary>
/// <remarks>The bytes go to the watch's screen with the page, so make the Source once and not each time the page is drawn.</remarks>
public static class ImageSource
{
    private const int LongestSignature = 12;

    /// <summary>A Source for the bytes of a PNG, JPEG or WebP file.</summary>
    /// <param name="image">The bytes.</param>
    /// <returns>The Source.</returns>
    /// <exception cref="ArgumentException">They are something else.</exception>
    public static string FromBytes(ReadOnlySpan<byte> image)
    {
        return $"data:{FindType(image)};base64,{Convert.ToBase64String(image)}";
    }

    /// <summary>A Source for a stream with a PNG, JPEG or WebP file, which stays open.</summary>
    /// <param name="stream">The file.</param>
    /// <param name="cancellationToken">Stops reading.</param>
    /// <returns>The Source.</returns>
    /// <exception cref="ArgumentException">It has something else.</exception>
    public static async Task<string> FromStreamAsync(Stream stream, CancellationToken cancellationToken = default)
    {
        using var image = new MemoryStream();
        await stream.CopyToAsync(image, cancellationToken);
        return FromBytes(image.GetBuffer().AsSpan(0, (int)image.Length));
    }

    private static string FindType(ReadOnlySpan<byte> image)
    {
        if (image.StartsWith((ReadOnlySpan<byte>)[0x89, 0x50, 0x4E, 0x47]))
        {
            return "image/png";
        }

        if (image.StartsWith((ReadOnlySpan<byte>)[0xFF, 0xD8, 0xFF]))
        {
            return "image/jpeg";
        }

        if (image.Length >= LongestSignature && image.StartsWith("RIFF"u8) && image[8..].StartsWith("WEBP"u8))
        {
            return "image/webp";
        }

        throw new ArgumentException("The bytes aren't a PNG, JPEG or WebP picture.", nameof(image));
    }
}
