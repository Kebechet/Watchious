using System.Globalization;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// How large the preview shows a text with the text size of the watch's settings, by Android's and Apple's own tables.
public class PreviewTextSizeTests
{
    [Theory]
    // A style of Material's in each of Android's tables, and one between two of their steps.
    [InlineData("wearos", "large", "Normal", 14, 14)]
    [InlineData("wearos", "large", "Small", 14, 13.16)]
    [InlineData("wearos", "small", "Largest", 14, 17.84)]
    [InlineData("wearos", "small", "Largest", 16, 19.36)]
    [InlineData("wearos", "small", "Largest", 30, 30)]
    // Apple's styles: caption, body and largeTitle.
    [InlineData("watchos", "46mm", "xLarge", 17, 17)]
    [InlineData("watchos", "46mm", "xSmall", 17, 14)]
    [InlineData("watchos", "40mm", "AX3", 16, 20)]
    [InlineData("watchos", "40mm", "AX3", 17, 23)]
    [InlineData("watchos", "40mm", "AX3", 40, 46)]
    public void Style_HasTheSizeOfTheWatchsSettings(string platform, string watch, string textSize, double size, double expected)
    {
        // Arrange
        using var page = CreatePage(platform, watch, textSize);

        // Act
        var shown = Number(page, $"textSizeOnWatch({size.ToString(CultureInfo.InvariantCulture)})");

        // Assert
        shown.ShouldBe(expected, 0.001);
    }

    [Theory]
    [InlineData("46mm", 17)]
    [InlineData("44mm", 17)]
    [InlineData("42mm", 16)]
    [InlineData("40mm", 16)]
    public void SmallAppleWatch_HasASmallerTextSizeOfItsOwn(string watch, double expected)
    {
        // Arrange
        using var page = CreatePage("watchos", watch, textSize: null);

        // Act
        var body = Number(page, "textSizeOnWatch(17)");

        // Assert
        body.ShouldBe(expected);
    }

    [Theory]
    // As it is where the user has changed nothing.
    [InlineData("wearos", "large", null, 28, 28)]
    [InlineData("watchos", "46mm", null, 28, 28)]
    [InlineData("watchos", "40mm", null, 28, 28)]
    [InlineData("wearos", "large", "Largest", 28, 28.64)]
    // Apple's body style has lines 2.5 points higher than its text: 25.5 for 23 points instead of 18.5 for 16.
    [InlineData("watchos", "40mm", "AX3", 10, 13.784)]
    [InlineData("watchos", "46mm", "AX3", 28, 31.953)]
    public void FontSizeOfTheApp_GrowsWithTheTextSize(string platform, string watch, string? textSize, double size, double expected)
    {
        // Arrange
        using var page = CreatePage(platform, watch, textSize);

        // Act
        var shown = Number(page, $"ownTextSizeOnWatch({size.ToString(CultureInfo.InvariantCulture)})");

        // Assert
        shown.ShouldBe(expected, 0.001);
    }

    [Theory]
    [InlineData("DirectionsRun", "directions_run")]
    [InlineData("Battery5Bar", "battery_5_bar")]
    [InlineData("_3dRotation", "3d_rotation")]
    [InlineData("AddAPhoto", "add_a_photo")]
    [InlineData("FormatTextdirectionLToR", "format_textdirection_l_to_r")]
    [InlineData("Crop169", "crop_16_9")]
    [InlineData("Grid4x4", "grid_4x4")]
    public void MaterialIcon_HasTheNameThatTheFontKnows(string composeName, string expected)
    {
        // Arrange
        using var page = new PreviewPage("wearos");

        // Act
        var name = page.Evaluate($"window.watchiousIcons.glyph('wearos', {{ materialIcon: '{composeName}' }}).textContent");

        // Assert
        name.ShouldBe(expected);
    }

    private static PreviewPage CreatePage(string platform, string watch, string? textSize)
    {
        var page = new PreviewPage(platform);
        page.Evaluate($"shownWatch = watches.find((watch) => watch.id === '{watch}'); pickedTextSize = {(textSize is null ? "null" : $"'{textSize}'")}; ''");
        return page;
    }

    private static double Number(PreviewPage page, string script)
    {
        return double.Parse(page.Evaluate($"String({script})"), CultureInfo.InvariantCulture);
    }
}
