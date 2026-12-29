using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PreviewBackButtonTests
{
    private const string Stack = "[...nodes.values()].find((node) => node.type === 'NavigationStack')";

    // Where the button is, or nothing.
    private const string Place = $"{Stack}.element.back.parentNode?.className ?? ''";

    [Theory]
    [InlineData("watchos", "navigation-stack")]
    [InlineData("wearos", "watch-case")]
    public void Button_IsOnTheScreen_OnlyWhereTheWatchHasOne(string platform, string expected)
    {
        // Arrange, Act
        using var firstPage = PreviewPage.OpenGolden(platform, "navigation", 1);
        using var secondPage = PreviewPage.OpenGolden(platform, "navigation", 2);
        using var firstPageAgain = PreviewPage.OpenGolden(platform, "navigation", 4);

        // Assert
        firstPage.Evaluate(Place).ShouldBeEmpty();
        secondPage.Evaluate(Place).ShouldBe(expected);
        firstPageAgain.Evaluate(Place).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("watchos")]
    [InlineData("wearos")]
    public void Button_IsGone_WhenTheAppStartsAgain(string platform)
    {
        // Arrange
        using var page = PreviewPage.OpenGolden(platform, "navigation", 2);

        // Act
        page.Evaluate("reset(); ''");

        // Assert
        page.Evaluate("[...root.element.childNodes, ...watchCase.childNodes].map((child) => child.className).join()").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("navigation", "back=1")]
    [InlineData("dialog", "dismissed=undefined")]
    public void Button_ClosesADialogFirst(string golden, string expected)
    {
        // Arrange
        using var page = PreviewPage.OpenGolden("wearos", golden, 2);
        page.Evaluate("window.sent = []; send = (node, name, value) => sent.push(`${name}=${value}`); ''");

        // Act
        page.Evaluate($"{Stack}.element.back.onclick(); ''");

        // Assert
        page.Evaluate("sent.join()").ShouldBe(expected);
    }
}
