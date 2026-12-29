using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PreviewIconTests
{
    [Theory]
    [InlineData("watchos", "{ appleSymbol: 'figure.hiking' }", "symbol-name figure.hiking")]
    [InlineData("watchos", "{ appleSymbol: 'figure.hiking', materialIcon: 'Hiking', icon: 'Walk' }", "material-icon hiking (figure.hiking)")]
    [InlineData("watchos", "{ appleSymbol: 'figure.hiking', icon: 'Walk' }", "material-icon directional directions_walk (figure.hiking)")]
    [InlineData("watchos", "{ materialIcon: 'Hiking', icon: 'Walk' }", "material-icon directional directions_walk")]
    [InlineData("watchos", "{ materialIcon: 'Hiking' }", "nothing")]
    [InlineData("wearos", "{ appleSymbol: 'figure.hiking', materialIcon: 'Hiking', icon: 'Walk' }", "material-icon hiking")]
    [InlineData("wearos", "{ appleSymbol: 'figure.hiking', icon: 'Walk' }", "material-icon directional directions_walk")]
    [InlineData("wearos", "{ appleSymbol: 'figure.hiking' }", "nothing")]
    public void Icon_IsTheOneOfTheWatch_OrStandsInForIt(string platform, string names, string expected)
    {
        // Arrange
        using var page = new PreviewPage(platform);

        // Act
        var drawn = page.Evaluate($$"""
            (() => {
                const glyph = window.watchiousIcons.glyph("{{platform}}", {{names}});
                return glyph ? `${glyph.className.replace("icon ", "")} ${glyph.textContent}${glyph.title ? ` (${glyph.title})` : ""}` : "nothing";
            })()
            """);

        // Assert
        drawn.ShouldBe(expected);
    }
}
