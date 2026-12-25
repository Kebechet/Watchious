using System.Xml.Linq;
using Shouldly;
using SkiaSharp;
using Watchious.AppIcon;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class AppIconTests : IDisposable
{
    private static readonly SKColor Navy = new(0x17, 0x12, 0x2B);
    private static readonly SKColor Lavender = new(0xB9, 0xA6, 0xFF);

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-appicon-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("65%", 0.65f)]
    [InlineData(" 100% ", 1f)]
    [InlineData("1%", 0.01f)]
    [InlineData("72.5%", 0.725f)]
    public void ParseSize_ReadsAPercentage(string text, float size)
    {
        // Act
        var parsed = AppIconSettings.ParseSize(text);

        // Assert
        parsed.ShouldBe(size, 0.0001f);
    }

    [Theory]
    [InlineData("65")]
    [InlineData("0.65")]
    [InlineData("0%")]
    [InlineData("120%")]
    [InlineData("big%")]
    public void ParseSize_NotAPercentageFrom1To100_Throws(string text)
    {
        // Act
        Action parse = () => AppIconSettings.ParseSize(text);

        // Assert
        parse.ShouldThrow<AppIconException>().Message.ShouldContain("ForegroundSize");
    }

    [Theory]
    [InlineData("#512BD4", 0xFF512BD4u)]
    [InlineData("512BD4", 0xFF512BD4u)]
    [InlineData("#80FF0000", 0x80FF0000u)]
    [InlineData("#F0A", 0xFFFF00AAu)]
    public void ParseColor_ReadsMauisHexForms(string text, uint argb)
    {
        // Act
        var color = AppIconSettings.ParseColor(text, "BackgroundColor");

        // Assert
        ((uint)color).ShouldBe(argb);
    }

    [Theory]
    [InlineData("purple")]
    [InlineData("#12345")]
    [InlineData("#GG0000")]
    public void ParseColor_NotAHexColor_Throws(string text)
    {
        // Act
        Action parse = () => AppIconSettings.ParseColor(text, "BackgroundColor");

        // Assert
        parse.ShouldThrow<AppIconException>().Message.ShouldContain("BackgroundColor");
    }

    [Fact]
    public void DrawWatchOS_IsAnOpaque1024Icon_WithThePictureAtItsSize()
    {
        // Arrange
        var settings = new AppIconSettings(Ring(), 0.65f, null, Navy, null);

        // Act
        using var icon = AppIconRenderer.DrawWatchOS(settings);
        using var pixels = SKBitmap.FromImage(icon);

        // Assert: the ring's 760 wide picture takes 65% of 1024, so its outer edge is 333 from the middle.
        icon.Width.ShouldBe(1024);
        icon.Height.ShouldBe(1024);
        icon.AlphaType.ShouldBe(SKAlphaType.Opaque);
        pixels.GetPixel(4, 4).ShouldBe(Navy);
        pixels.GetPixel(512, 512).ShouldBe(Lavender);
        pixels.GetPixel(512 - 325, 512).ShouldBe(Lavender);
        pixels.GetPixel(512 - 345, 512).ShouldBe(Navy);
    }

    [Fact]
    public void DrawWatchOS_TintColor_PaintsThePictureInIt()
    {
        // Arrange
        var settings = new AppIconSettings(Ring(), 0.65f, SKColors.White, Navy, null);

        // Act
        using var icon = AppIconRenderer.DrawWatchOS(settings);
        using var pixels = SKBitmap.FromImage(icon);

        // Assert
        pixels.GetPixel(512, 512).ShouldBe(SKColors.White);
        pixels.GetPixel(4, 4).ShouldBe(Navy);
    }

    [Fact]
    public void DrawWatchOS_PngPictureAndBackgroundFile_AreDrawn()
    {
        // Arrange
        var picture = Png("red.png", 100, 100, SKColors.Red);
        var background = Png("green.png", 10, 20, SKColors.Lime);
        var settings = new AppIconSettings(picture, 0.5f, null, Navy, background);

        // Act
        using var icon = AppIconRenderer.DrawWatchOS(settings);
        using var pixels = SKBitmap.FromImage(icon);

        // Assert: the background covers the whole icon; the picture takes the middle half.
        pixels.GetPixel(4, 4).ShouldBe(SKColors.Lime);
        pixels.GetPixel(512, 512).ShouldBe(SKColors.Red);
        pixels.GetPixel(240, 512).ShouldBe(SKColors.Lime);
    }

    [Fact]
    public void DrawWearOS_LayersCoverTheShownMiddle()
    {
        // Arrange
        var settings = new AppIconSettings(Ring(), 0.65f, null, Navy, null);

        // Act
        using var foreground = AppIconRenderer.DrawWearOSForeground(settings);
        using var background = AppIconRenderer.DrawWearOSBackground(settings);
        using var foregroundPixels = SKBitmap.FromImage(foreground);
        using var backgroundPixels = SKBitmap.FromImage(background);

        // Assert: 65% of the 288 pixels the launcher shows; around the picture the foreground is transparent.
        foreground.Width.ShouldBe(432);
        foregroundPixels.GetPixel(4, 4).Alpha.ShouldBe((byte)0);
        foregroundPixels.GetPixel(216, 216).ShouldBe(Lavender);
        foregroundPixels.GetPixel(216 - 90, 216).ShouldBe(Lavender);
        foregroundPixels.GetPixel(216 - 100, 216).Alpha.ShouldBe((byte)0);
        backgroundPixels.GetPixel(4, 4).ShouldBe(Navy);
        backgroundPixels.GetPixel(216, 216).ShouldBe(Navy);
    }

    [Fact]
    public void WriteWatchOS_WritesTheIconSet_AndKeepsTheCatalogsOwnContents()
    {
        // Arrange
        var catalog = Path.Combine(_folder, "Assets.xcassets");
        Directory.CreateDirectory(catalog);
        File.WriteAllText(Path.Combine(catalog, "Contents.json"), "the app's");

        // Act
        AppIconRenderer.WriteWatchOS(new AppIconSettings(Ring(), 0.65f, null, Navy, null), catalog);

        // Assert
        File.Exists(Path.Combine(catalog, "AppIcon.appiconset", "AppIcon.png")).ShouldBeTrue();
        File.ReadAllText(Path.Combine(catalog, "AppIcon.appiconset", "Contents.json")).ShouldContain("\"platform\" : \"watchos\"");
        File.ReadAllText(Path.Combine(catalog, "Contents.json")).ShouldBe("the app's");
    }

    [Fact]
    public void WriteWearOS_WritesAnAdaptiveIcon_ThatNamesItsLayers()
    {
        // Arrange
        var resources = Path.Combine(_folder, "res");

        // Act
        AppIconRenderer.WriteWearOS(new AppIconSettings(Ring(), 0.65f, null, Navy, null), resources);

        // Assert
        var icon = File.ReadAllText(Path.Combine(resources, "mipmap-anydpi-v26", "appicon.xml"));
        icon.ShouldContain("<adaptive-icon");
        icon.ShouldContain("@mipmap/appicon_background");
        icon.ShouldContain("<foreground android:drawable=\"@mipmap/appicon_foreground\" />");
        icon.ShouldContain("<monochrome android:drawable=\"@mipmap/appicon_foreground\" />");
        File.Exists(Path.Combine(resources, "mipmap-xxxhdpi", "appicon_background.png")).ShouldBeTrue();
        File.Exists(Path.Combine(resources, "mipmap-xxxhdpi", "appicon_foreground.png")).ShouldBeTrue();
    }

    [Fact]
    public void WriteWearOS_WritesASplashScreen_ForBothWaysOfDrawingIt()
    {
        // Arrange
        var resources = Path.Combine(_folder, "res");
        XNamespace android = "http://schemas.android.com/apk/res/android";

        // Act
        AppIconRenderer.WriteWearOS(new AppIconSettings(Ring(), 0.65f, null, Navy, null), resources);

        // Assert
        var wearOS3 = XDocument.Load(Path.Combine(resources, "values", "watchious_theme.xml")).Descendants("style").ShouldHaveSingleItem();
        wearOS3.Attribute("name")!.Value.ShouldBe("Theme.Watchious");
        wearOS3.Elements("item").Single(item => item.Attribute("name")!.Value == "android:windowBackground").Value.ShouldBe("@drawable/watchious_splash");
        var newer = XDocument.Load(Path.Combine(resources, "values-v31", "watchious_theme.xml")).Descendants("style").ShouldHaveSingleItem();
        newer.Attribute("name")!.Value.ShouldBe("Theme.Watchious");
        newer.Elements("item").Single(item => item.Attribute("name")!.Value == "android:windowSplashScreenAnimatedIcon").Value.ShouldBe("@drawable/watchious_splash_icon");
        foreach (var drawable in new[] { "watchious_splash", "watchious_splash_icon" })
        {
            var icon = XDocument.Load(Path.Combine(resources, "drawable", $"{drawable}.xml")).Descendants("item").Last();
            icon.Attribute(android + "drawable")!.Value.ShouldBe("@mipmap/appicon");
            icon.Attribute(android + "width")!.Value.ShouldBe("48dp");
        }
    }

    [Fact]
    public void DrawWearOSNotificationIcon_IsThePicturesShapeInWhite()
    {
        // Act
        using var icon = AppIconRenderer.DrawWearOSNotificationIcon(Ring());
        using var pixels = SKBitmap.FromImage(icon);

        // Assert: the ring and the dot of the lavender picture, 88 of 96 pixels wide; between them nothing.
        icon.Width.ShouldBe(96);
        pixels.GetPixel(48, 48).ShouldBe(SKColors.White);
        pixels.GetPixel(48 - 40, 48).ShouldBe(SKColors.White);
        pixels.GetPixel(48 - 24, 48).Alpha.ShouldBe((byte)0);
        pixels.GetPixel(2, 48).Alpha.ShouldBe((byte)0);
    }

    [Fact]
    public void WriteWearOS_NotificationIconOfItsOwn_IsTheShapeInOneColor()
    {
        // Arrange
        var resources = Path.Combine(_folder, "res");
        var photo = Png("photo.png", 100, 100, SKColors.Red);

        // Act
        AppIconRenderer.WriteWearOS(new AppIconSettings(photo, 1f, null, Navy, null), resources, Ring());

        // Assert
        File.ReadAllText(Path.Combine(resources, "mipmap-anydpi-v26", "appicon.xml")).ShouldContain("<monochrome android:drawable=\"@mipmap/appicon_monochrome\" />");
        using var monochrome = Decode(Path.Combine(resources, "mipmap-xxxhdpi", "appicon_monochrome.png"));
        monochrome.GetPixel(216, 216).Alpha.ShouldBe((byte)255);
        monochrome.GetPixel(216 - 70, 216).Alpha.ShouldBe((byte)0);
        using var notificationIcon = Decode(Path.Combine(resources, "drawable-xxxhdpi", "watchious_notification_icon.png"));
        notificationIcon.GetPixel(48, 48).ShouldBe(SKColors.White);
        notificationIcon.GetPixel(48 - 24, 48).Alpha.ShouldBe((byte)0);
    }

    [Fact]
    public void HasShape_OnlyAPictureWithTransparentParts()
    {
        // Arrange
        var square = Png("square.png", 100, 60, SKColors.Red);

        // Act
        var hasRing = AppIconRenderer.HasShape(Ring());
        var hasSquare = AppIconRenderer.HasShape(square);

        // Assert
        hasRing.ShouldBeTrue();
        hasSquare.ShouldBeFalse();
    }

    [Fact]
    public void Draw_MissingOrUnsupportedPicture_Throws()
    {
        // Arrange
        var missing = new AppIconSettings(Path.Combine(_folder, "nope.svg"), 0.65f, null, Navy, null);
        var gif = Path.Combine(_folder, "logo.gif");
        File.WriteAllText(gif, "GIF89a");
        var unsupported = new AppIconSettings(gif, 0.65f, null, Navy, null);

        // Act
        Action drawMissing = () => AppIconRenderer.DrawWatchOS(missing);
        Action drawUnsupported = () => AppIconRenderer.DrawWatchOS(unsupported);

        // Assert
        drawMissing.ShouldThrow<AppIconException>().Message.ShouldContain("doesn't exist");
        drawUnsupported.ShouldThrow<AppIconException>().Message.ShouldContain("SVG, PNG or JPEG");
    }

    // Skia opens a file so that a process which another test starts at that moment keeps it open too, and Dispose can't delete it.
    private static SKBitmap Decode(string path)
    {
        return SKBitmap.Decode(File.ReadAllBytes(path));
    }

    // The template's icon: a ring and a dot in a 760 wide square.
    private string Ring()
    {
        var path = Path.Combine(_folder, "ring.svg");
        File.WriteAllText(path, """
            <svg xmlns="http://www.w3.org/2000/svg" width="760" height="760" viewBox="-380 -380 760 760">
              <circle r="340" fill="none" stroke="#B9A6FF" stroke-width="80"/>
              <circle r="90" fill="#B9A6FF"/>
            </svg>
            """);
        return path;
    }

    private string Png(string name, int width, int height, SKColor color)
    {
        var path = Path.Combine(_folder, name);
        using var bitmap = new SKBitmap(width, height);
        bitmap.Erase(color);
        using var data = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(path, data.ToArray());
        return path;
    }
}
