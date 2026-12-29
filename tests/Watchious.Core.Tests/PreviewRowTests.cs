using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PreviewRowTests
{
    [Theory]
    // On an Apple Watch the buttons take what the others leave, unless a Spacer or a scrolling row is around them.
    [InlineData("watchos", """
        Label: shares, Image: shares, Button: 1 1 0, VStack: shares
        Label: shares, Slider: 1 1 0
        Label: 0 1 auto, Spacer: keeps, IconButton: keeps, ProgressView: keeps
        Label: shares, Image: shares
        IconButton: shares, IconButton: 0 0 auto, Button: shares, Button: 0 1 auto, Toggle: 1 1 0
        Button: shares, IconButton: keeps
        """)]
    [InlineData("wearos", """
        Label: shares, Image: shares, Button: shares, VStack: shares
        Label: shares, Slider: 1 1 0
        Label: 0 1 auto, Spacer: keeps, IconButton: keeps, ProgressView: keeps
        Label: shares, Image: shares
        IconButton: keeps, IconButton: 0 0 auto, Button: shares, Button: 0 1 auto, Toggle: shares
        Button: shares, IconButton: keeps
        """)]
    public async Task Row_IsSharedByWhatHasNoWidthOfItsOwn(string platform, string expected)
    {
        // Arrange
        var host = new GoldenHost("Rows");
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<PreviewRowsPage>().Build();
        await app.StartAsync(host);
        using var page = new PreviewPage(platform);

        // Act
        foreach (var batch in GoldenFile.Parse(host.Text))
        {
            page.Apply(batch.Patches).ShouldBeNull();
        }

        // Assert
        var rows = page.Evaluate("""
            [...nodes.values()].filter((node) => node.type === 'HStack')
                .map((row) => row.children.map((child) => `${child.type}: ${describe(child)}`).join(', ')).join('\n');

            // An IconButton stays a circle: the element around it has the width.
            function describe({ element, wrapper }) {
                return element.classList.contains('shares-row') || wrapper?.style.display === '' ? 'shares' : element.style.flex || 'keeps';
            }
            """);
        rows.ShouldBe(expected.ReplaceLineEndings("\n"));
    }
}
