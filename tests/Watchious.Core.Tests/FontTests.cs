using Microsoft.AspNetCore.Components;
using Shouldly;
using Watchious.Controls;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// The app's own fonts. How they look is in the golden file "fonts".
public class FontTests
{
    [Fact]
    public async Task Fonts_AreSentByEveryNameThatFindsThem()
    {
        // Arrange
        await using var app = WatchiousApp.CreateBuilder()
            .UseWatchiousApp<EmptyPage>()
            .ConfigureFonts(fonts => fonts.AddFont("Inter-Regular.ttf", "Inter").AddFont("Icons.OTF"))
            .ConfigureFonts(fonts => fonts.AddFont("Inter-Bold.ttf", "InterBold"))
            .Build();
        var host = new RecordingHost();

        // Act
        await app.StartAsync(host);

        // Assert
        host.LastTree.Single("NavigationStack").Attributes["Fonts"]!.Split('\n')
            .ShouldBe(["Icons=Icons.OTF", "Inter=Inter-Regular.ttf", "Inter-Bold=Inter-Bold.ttf", "Inter-Regular=Inter-Regular.ttf", "InterBold=Inter-Bold.ttf"]);
    }

    [Fact]
    public async Task AnAppWithoutFonts_SendsNone()
    {
        // Arrange
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<EmptyPage>().Build();
        var host = new RecordingHost();

        // Act
        await app.StartAsync(host);

        // Assert
        host.LastTree.Single("NavigationStack").Attributes.ShouldNotContainKey("Fonts");
    }

    [Theory]
    [InlineData("Inter", "Inter")]
    [InlineData("Inter.woff2", "Inter")]
    [InlineData("Fonts/Inter.ttf", "Inter")]
    [InlineData(@"Fonts\Inter.ttf", "Inter")]
    [InlineData("", "Inter")]
    [InlineData("In=ter.ttf", null)]
    [InlineData("Inter.ttf", "In=ter")]
    [InlineData("Inter.ttf", "In\nter")]
    public void AddFont_WithANameThatCannotBeUsed_Throws(string fileName, string? alias)
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder();

        // Act
        var add = () => builder.ConfigureFonts(fonts => fonts.AddFont(fileName, alias));

        // Assert
        add.ShouldThrow<ArgumentException>();
    }

    [Theory]
    [InlineData(typeof(Label))]
    [InlineData(typeof(Button))]
    [InlineData(typeof(NavigationLink))]
    public async Task FontFamily_IsSent(Type control)
    {
        // Act
        var named = await SingleControl.RenderAsync(control, new() { [nameof(Label.FontFamily)] = "Inter" });
        var empty = await SingleControl.RenderAsync(control, new() { [nameof(Label.FontFamily)] = "" });

        // Assert
        named.Attributes.GetValueOrDefault(nameof(Label.FontFamily)).ShouldBe("Inter");
        empty.Attributes.ShouldNotContainKey(nameof(Label.FontFamily));
    }

    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Preview_ShowsATextInItsFont(string platform)
    {
        // Arrange
        using var withFont = PreviewPage.OpenGolden(platform, "fonts", steps: 1);
        using var withoutFont = PreviewPage.OpenGolden(platform, "fonts", steps: 4);
        const string families = "[...nodes.values()].filter((node) => node.type === 'Label').map((node) => node.element.style.fontFamily).join('|')";

        // Act
        var fonts = withFont.Evaluate(families);
        var ownFonts = withoutFont.Evaluate(families);

        // Assert
        fonts.ShouldBe(string.Join('|', Enumerable.Repeat("app-font-0, system-ui, sans-serif", 4)));
        ownFonts.ShouldBe("|");
    }

    private sealed class EmptyPage : ComponentBase;
}
