using System.Globalization;
using SkiaSharp;

namespace Watchious.Images;

// A WatchiousImage item: a file of Resources/Images, and the size it is shown at, in dp on Wear OS and points on watchOS.
public sealed record AppImage(string Path, SKSize? BaseSize)
{
    public string Name => System.IO.Path.GetFileNameWithoutExtension(Path);

    // The others go into the app as they are, one pixel for each dp or point.
    public bool IsDrawn => BaseSize is not null || IsSvg;

    public bool IsJpeg => HasExtension(".jpg") || HasExtension(".jpeg");

    public bool IsSvg => HasExtension(".svg");

    // As MAUI's: "40,20" for the width and the height, or "40" for both.
    public static SKSize ParseBaseSize(string text)
    {
        var parts = text.Split([',', ';'], StringSplitOptions.TrimEntries);
        var sizes = new List<float>();
        foreach (var part in parts)
        {
            var isNumber = float.TryParse(part, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var size);
            if (isNumber && size > 0)
            {
                sizes.Add(size);
            }
        }

        if (parts.Length > 2 || sizes.Count != parts.Length)
        {
            throw new ImageException($"BaseSize '{text}' isn't a size: use a width and a height, such as 40,20, or one number for both.");
        }

        return new SKSize(sizes[0], sizes[^1]);
    }

    private bool HasExtension(string extension) => System.IO.Path.GetExtension(Path).Equals(extension, StringComparison.OrdinalIgnoreCase);
}
