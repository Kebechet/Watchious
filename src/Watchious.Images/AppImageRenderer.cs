using System.Globalization;
using SkiaSharp;

namespace Watchious.Images;

// Draws the app's images in the sizes that its watches need, so that they are sharp and take no more memory than what is shown.
public static class AppImageRenderer
{
    // The height of an Apple Watch Ultra 4, in points.
    public const int LongestScreenSide = 257;

    // Every Apple Watch has two pixels for a point.
    public const int WatchOSScale = 2;

    // Pixels for a dp by resource folder. No watch has fewer than hdpi, and Android takes the closest one for those in between.
    public static readonly IReadOnlyList<(string Folder, float Scale)> WearOSDensities =
        [("drawable-hdpi", 1.5f), ("drawable-xhdpi", 2), ("drawable-xxhdpi", 3)];

    // The size that an Image without a WidthRequest or HeightRequest has. A picture keeps its proportions within the BaseSize.
    public static SKSize GetShownSize(AppImage image)
    {
        using var artwork = Load(image);
        return GetShownSize(image, artwork);
    }

    public static bool IsFarLargerThanAScreen(SKSize shownSize) =>
        Math.Max(shownSize.Width, shownSize.Height) > 2 * LongestScreenSide;

    // Android enlarges an image that isn't drawn for its densities, with four bytes for each pixel.
    public static long GetLargestMemory(SKSize shownSize) => (long)(shownSize.Width * 2 * shownSize.Height * 2 * 4);

    // <resources>/drawable-xhdpi/logo.png
    public static void WriteWearOS(AppImage image, string resources)
    {
        using var artwork = Load(image);
        foreach (var (folder, scale) in WearOSDensities)
        {
            Write(image, artwork, scale, Path.Combine(resources, folder), image.Name);
        }
    }

    // <folder>/logo@2x.png, which UIImage(named: "logo") finds in the app's bundle.
    public static void WriteWatchOS(AppImage image, string folder)
    {
        using var artwork = Load(image);
        Write(image, artwork, WatchOSScale, folder, $"{image.Name}@{WatchOSScale}x");
    }

    // <folder>/logo.svg around the picture that an Apple Watch gets: a browser takes a PNG for one with a pixel for each point.
    public static void WritePreview(AppImage image, string folder)
    {
        using var artwork = Load(image);
        using var picture = Draw(image, artwork, WatchOSScale);
        using var data = Encode(image, picture);
        var type = image.IsJpeg ? "image/jpeg" : "image/png";
        var width = (picture.Width / (float)WatchOSScale).ToString(CultureInfo.InvariantCulture);
        var height = (picture.Height / (float)WatchOSScale).ToString(CultureInfo.InvariantCulture);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, $"{image.Name}.svg"),
            $"""<svg xmlns="http://www.w3.org/2000/svg" width="{width}" height="{height}"><image width="{width}" height="{height}" href="data:{type};base64,{Convert.ToBase64String(data.Span)}"/></svg>""");
    }

    private static Artwork Load(AppImage image) => Artwork.Load(image.Path, "WatchiousImage");

    private static SKSize GetShownSize(AppImage image, Artwork artwork)
    {
        var own = artwork.Bounds.Size;
        // Drawing programs save an SVG in any size, which says little about the one it is shown at.
        var most = image.BaseSize ?? new SKSize(LongestScreenSide, LongestScreenSide);
        var scale = Math.Min(most.Width / own.Width, most.Height / own.Height);
        if (image.BaseSize is null && (!image.IsSvg || scale > 1))
        {
            return own;
        }

        return new SKSize(own.Width * scale, own.Height * scale);
    }

    private static void Write(AppImage image, Artwork artwork, float scale, string folder, string name)
    {
        using var picture = Draw(image, artwork, scale);
        using var data = Encode(image, picture);
        Directory.CreateDirectory(folder);
        using var file = File.Create(Path.Combine(folder, $"{name}{(image.IsJpeg ? ".jpg" : ".png")}"));
        data.SaveTo(file);
    }

    private static SKImage Draw(AppImage image, Artwork artwork, float scale)
    {
        var size = GetShownSize(image, artwork);
        var width = Math.Max(1, (int)MathF.Round(size.Width * scale));
        var height = Math.Max(1, (int)MathF.Round(size.Height * scale));
        using var colors = SKColorSpace.CreateSrgb();
        using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, image.IsJpeg ? SKAlphaType.Opaque : SKAlphaType.Premul, colors));
        surface.Canvas.Clear(image.IsJpeg ? SKColors.Black : SKColors.Transparent);
        artwork.DrawInto(surface.Canvas, SKRect.Create(width, height));
        return surface.Snapshot();
    }

    private static SKData Encode(AppImage image, SKImage picture) =>
        image.IsJpeg ? picture.Encode(SKEncodedImageFormat.Jpeg, 90) : picture.Encode(SKEncodedImageFormat.Png, 100);
}
