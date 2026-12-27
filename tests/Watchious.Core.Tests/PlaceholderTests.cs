using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// What a page shows while it loads, and how the rows of a List look (https://github.com/Kebechet/Watchious/issues/129).
public class PlaceholderTests
{
    [Theory]
    [InlineData(ListStyle.Automatic, null)]
    [InlineData(ListStyle.Plain, "Plain")]
    [InlineData(ListStyle.Elliptical, "Elliptical")]
    [InlineData(ListStyle.Carousel, "Carousel")]
    public async Task List_SendsItsStyle(ListStyle style, string? expected)
    {
        // Act
        var list = await SingleControl.RenderAsync(typeof(List), new() { [nameof(List.Style)] = style });

        // Assert
        list.Attributes.GetValueOrDefault(nameof(List.Style)).ShouldBe(expected);
    }

    [Theory]
    [InlineData(true, "true")]
    [InlineData(false, null)]
    public async Task Control_SendsWhetherItIsAPlaceholder(bool isPlaceholder, string? expected)
    {
        // Act
        var label = await SingleControl.RenderAsync(typeof(Label), new() { [nameof(View.IsPlaceholder)] = isPlaceholder });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(View.IsPlaceholder)).ShouldBe(expected);
    }

    [Fact]
    public async Task TestWatch_KnowsThatNobodyCanUseAPlaceholder()
    {
        // Arrange
        await using var watch = await TestWatch.StartAsync(() => WatchiousApp.CreateBuilder().UseWatchiousApp<PlaceholderPage>().Build());
        var start = watch.Find<Button>("Start");

        // Act
        var wasPlaceholder = start.IsPlaceholder;
        var description = watch.Describe();
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => start.TapAsync());
        await watch.Find<Button>("Load").TapAsync();
        await start.TapAsync();

        // Assert
        wasPlaceholder.ShouldBeTrue();
        description.ShouldContain("List (placeholder)");
        exception.Message.ShouldBe("Button \"Start\" is a placeholder, which nobody can use.");
        start.IsPlaceholder.ShouldBeFalse();
        watch.Title.ShouldBe("1 starts");
    }

    // Its rows have no platter of their own on Wear OS. One that keeps its own width doesn't fill it on an Apple Watch either.
    [Theory]
    [InlineData("wearos", "control control control control -")]
    [InlineData("watchos", "row row control row -")]
    public void Preview_FillsTheRowOfAnAppleWatch(string platform, string expected)
    {
        // Arrange
        using var page = OpenGolden(platform, "list-styles", steps: 1);

        // Act
        var filled = page.Evaluate("""
            [...nodes.values()].filter((node) => node.parent?.type === 'List')
                .map((node) => (node.wrapper.style.background ? 'row' : node.element.style.background ? 'control' : '-'))
                .join(' ')
            """);

        // Assert
        filled.ShouldBe(expected);
    }

    [Fact]
    public void Preview_IgnoresTouchesOfAPlaceholder()
    {
        // Arrange
        using var loading = OpenGolden("wearos", "placeholders", steps: 1);
        using var loaded = OpenGolden("wearos", "placeholders", steps: 2);

        // Assert
        PointerEvents(loading).ShouldBe("none");
        PointerEvents(loaded).ShouldBe("");
    }

    private static string PointerEvents(PreviewPage page)
    {
        return page.Evaluate("[...nodes.values()].find((node) => node.type === 'Card').element.style.pointerEvents");
    }

    private static PreviewPage OpenGolden(string platform, string name, int steps)
    {
        var page = new PreviewPage(platform);
        var golden = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "golden", $"{name}.golden"));
        foreach (var batch in GoldenFile.Parse(golden).Take(steps))
        {
            page.Apply(batch.Patches).ShouldBeNull();
        }

        return page;
    }
}
