using SkiaSharp;

namespace Watchious.Images;

// Draws a card as its Tile looks (CardTile.kt, with Material's own colors), for the watch's list of Tiles: the title under the app's icon, and
// a container with a ring and a text, an icon and a text, or only an icon. Google asks for 400 x 400 pixels:
// https://developer.android.com/training/wearables/tiles/preview-checklist
public static class TilePictureRenderer
{
    public const int Size = 400;

    private const string FontName = "Roboto-Medium.ttf";

    // The Tile on a watch of 227 dp, the size of most.
    private const float ScreenSize = 227;
    private const float Padding = 12;
    private const float RowIconSize = 24;
    private const float LargeIconSize = 32;
    private const float RingStroke = 8;
    private const int MaxLines = 4;

    private static readonly SKRect AppIconBox = SKRect.Create(ScreenSize / 2 - 12, 3, 24, 24);
    private static readonly SKRect Container = new(23, 53.5f, 204, 189);
    private static readonly SKColor ContainerColor = new(0xff332e3c);
    private static readonly SKColor TrackColor = new(0xff575063);
    private static readonly SKColor PrimaryColor = new(0xffe9ddff);
    private static readonly SKColor TextColor = new(0xfff6edff);

    // Whether the build has the letters of the text: Latin, Greek and Cyrillic ones.
    public static bool CanDraw(string text)
    {
        using var typeface = EmbeddedFont.Load(FontName);
        using var font = new SKFont(typeface);
        return font.ContainsGlyphs(text);
    }

    public static void Write(TilePicture picture, AppIconSettings? appIcon, string? notificationIcon, string? image, string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using var tile = Draw(picture, appIcon, notificationIcon, image);
        using var data = tile.Encode(SKEncodedImageFormat.Png, 100);
        using var file = File.Create(path);
        data.SaveTo(file);
    }

    // image is the file of the card's own Image.
    public static SKImage Draw(TilePicture picture, AppIconSettings? appIcon, string? notificationIcon, string? image)
    {
        using var surface = SKSurface.Create(new SKImageInfo(Size, Size, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Black);
        canvas.Scale(Size / ScreenSize);
        using var typeface = EmbeddedFont.Load(FontName);
        DrawAppIcon(canvas, appIcon);
        DrawLine(canvas, typeface, picture.Title, 14, SKColors.White, ScreenSize / 2, 39.5f, Container.Width - 36, SKTextAlign.Center);
        if (picture.Value is not null)
        {
            DrawRingCard(canvas, typeface, picture, picture.Value.Value, image);
            return surface.Snapshot();
        }

        using (var paint = CreatePaint(ContainerColor))
        {
            canvas.DrawRoundRect(Container, 26, 26, paint);
        }

        if (picture.Text is null)
        {
            var box = SKRect.Create(Container.MidX - LargeIconSize / 2, Container.MidY - LargeIconSize / 2, LargeIconSize, LargeIconSize);
            var isDrawn = DrawIcon(canvas, picture, image, box);
            var shape = notificationIcon ?? appIcon?.Foreground;
            if (!isDrawn && shape is not null)
            {
                DrawShape(canvas, shape, "Include", box);
            }
        }
        else
        {
            DrawText(canvas, typeface, picture, picture.Text, image);
        }

        return surface.Snapshot();
    }

    private static void DrawAppIcon(SKCanvas canvas, AppIconSettings? appIcon)
    {
        if (appIcon is null)
        {
            return;
        }

        using var icon = AppIconRenderer.DrawWatchOS(appIcon);
        using var circle = new SKRoundRect(AppIconBox, AppIconBox.Width / 2);
        canvas.Save();
        canvas.ClipRoundRect(circle, antialias: true);
        canvas.DrawImage(icon, AppIconBox, new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));
        canvas.Restore();
    }

    private static void DrawRingCard(SKCanvas canvas, SKTypeface typeface, TilePicture picture, double value, string? image)
    {
        using (var paint = CreatePaint(ContainerColor))
        {
            canvas.DrawRoundRect(Container, Container.Height / 2, Container.Height / 2, paint);
        }

        var diameter = Container.Width * 0.295f;
        var ring = SKRect.Create(Container.Left + Container.Width * 0.062f, Container.MidY - diameter / 2, diameter, diameter);
        DrawRing(canvas, ring, (float)Math.Clamp(value, 0, 1));
        var iconSize = diameter * 0.4f;
        DrawIcon(canvas, picture, image, SKRect.Create(ring.MidX - iconSize / 2, ring.MidY - iconSize / 2, iconSize, iconSize));
        if (picture.Text is not null)
        {
            var size = picture.Text.Length <= 5 ? 24 : picture.Text.Length <= 8 ? 18 : 14;
            var left = Container.Left + Container.Width * 0.42f;
            DrawLine(canvas, typeface, picture.Text, size, TextColor, left, Container.MidY, Container.Right - Padding - left, SKTextAlign.Left);
        }
    }

    private static void DrawRing(SKCanvas canvas, SKRect box, float value)
    {
        box.Inflate(-RingStroke / 2, -RingStroke / 2);
        using var paint = CreatePaint(PrimaryColor);
        paint.Style = SKPaintStyle.Stroke;
        paint.StrokeWidth = RingStroke;
        paint.StrokeCap = SKStrokeCap.Round;
        // From the end of one round end to the next, seen from the middle.
        var gap = (RingStroke + 4) / (MathF.PI * box.Width) * 360;
        var end = value * 360;
        if (end + gap * 2 < 360)
        {
            paint.Color = TrackColor;
            canvas.DrawArc(box, -90 + end + gap, 360 - end - gap * 2, false, paint);
            paint.Color = PrimaryColor;
        }

        canvas.DrawArc(box, -90, Math.Max(end, 0.1f), false, paint);
    }

    // The icon beside the text, or the text in the middle.
    private static void DrawText(SKCanvas canvas, SKTypeface typeface, TilePicture picture, string text, string? image)
    {
        var size = text.Length <= 8 ? 24 : text.Length <= 14 ? 16 : 14;
        var lineHeight = size + 2;
        var iconBox = SKRect.Create(Container.Left + Padding, Container.MidY - RowIconSize / 2, RowIconSize, RowIconSize);
        var hasIcon = DrawIcon(canvas, picture, image, iconBox);
        var left = hasIcon ? iconBox.Right + 8 : Container.Left + Padding;
        var width = Container.Right - Padding - left;
        using var font = new SKFont(typeface, size);
        var lines = Wrap(font, text, width);
        var middle = Container.MidY - lineHeight * (lines.Count - 1) / 2f;
        foreach (var line in lines)
        {
            DrawLine(canvas, typeface, line, size, TextColor, hasIcon ? left : left + width / 2, middle, width, hasIcon ? SKTextAlign.Left : SKTextAlign.Center);
            middle += lineHeight;
        }
    }

    private static List<string> Wrap(SKFont font, string text, float width)
    {
        var lines = new List<string>();
        foreach (var word in text.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var longer = lines.Count == 0 ? word : $"{lines[^1]} {word}";
            if (lines.Count > 0 && (lines.Count == MaxLines || font.MeasureText(longer) <= width))
            {
                lines[^1] = longer;
            }
            else
            {
                lines.Add(word);
            }
        }

        return lines;
    }

    // In one line around the middle, with ... when it is too long.
    private static void DrawLine(SKCanvas canvas, SKTypeface typeface, string text, float size, SKColor color, float x, float middle, float width, SKTextAlign align)
    {
        using var font = new SKFont(typeface, size) { Subpixel = true };
        using var paint = CreatePaint(color);
        var shown = text;
        while (font.MeasureText(shown) > width && shown.Length > 2)
        {
            shown = shown[..^2].TrimEnd() + "…";
        }

        canvas.DrawText(shown, x, middle + font.Metrics.CapHeight / 2, align, font, paint);
    }

    private static bool DrawIcon(SKCanvas canvas, TilePicture picture, string? image, SKRect box)
    {
        if (image is not null)
        {
            DrawShape(canvas, image, "Image", box);
            return true;
        }

        var name = MaterialIconFont.NameOf(picture.Icon, picture.MaterialIcon);
        using var path = name is null ? null : MaterialIconFont.CreatePath(name, box);
        if (path is null)
        {
            return false;
        }

        using var paint = CreatePaint(PrimaryColor);
        canvas.DrawPath(path, paint);
        return true;
    }

    private static void DrawShape(SKCanvas canvas, string file, string setting, SKRect box)
    {
        using var artwork = Artwork.Load(file, setting);
        using var paint = CreatePaint(PrimaryColor);
        paint.ColorFilter = SKColorFilter.CreateBlendMode(PrimaryColor, SKBlendMode.SrcIn);
        artwork.DrawInside(canvas, box, paint);
    }

    private static SKPaint CreatePaint(SKColor color)
    {
        return new SKPaint { Color = color, IsAntialias = true };
    }
}
