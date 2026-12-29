using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PreviewRowTests
{
    [Theory]
    [InlineData("watchos")]
    [InlineData("wearos")]
    public async Task Row_IsSharedByWhatHasNoWidthOfItsOwn(string platform)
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
                .map((row) => row.children.map((child) => `${child.type}: ${describe(child.element)}`).join(', ')).join('\n');

            function describe(element) {
                return element.classList.contains('shares-row') ? 'shares' : element.style.flex || 'keeps';
            }
            """);
        rows.ShouldBe("""
            Label: shares, Image: shares, Button: shares, VStack: shares
            Label: shares, Slider: 1 1 0
            Label: 0 1 auto, Spacer: keeps, IconButton: keeps, ProgressView: keeps
            Label: shares, Image: shares
            """.ReplaceLineEndings("\n"));
    }
}
