using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class WearControlsTests
{
    [Fact]
    public async Task WearControls_SendTheirTexts()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<WearControlsPage>().Build();

        // Act
        await app.StartAsync(host);

        // Assert
        host.Errors.ShouldBeEmpty();
        host.LastTree.Single("Wear.TimeText").Attribute("Text").ShouldBe("Run");
        host.LastTree.Single("Wear.CurvedText").Attribute("Text").ShouldBe("Swipe");
    }
}
