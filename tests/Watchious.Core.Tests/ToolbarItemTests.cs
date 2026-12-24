using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class ToolbarItemTests
{
    [Fact]
    public async Task ToolbarItem_SendsWhatIsSet()
    {
        // Act
        var item = await SingleControl.RenderAsync(typeof(ToolbarItem), new Dictionary<string, object?>
        {
            [nameof(ToolbarItem.Text)] = "Add",
            [nameof(ToolbarItem.Icon)] = Icon.Plus,
            [nameof(ToolbarItem.Placement)] = ToolbarItemPlacement.TopTrailing,
            [nameof(ToolbarItem.IsEnabled)] = false,
            [nameof(ToolbarItem.IsVisible)] = false,
        });

        // Assert
        item.Attribute("Text").ShouldBe("Add");
        item.Attribute("Icon").ShouldBe("Plus");
        item.Attribute("Placement").ShouldBe("TopTrailing");
        item.Attribute("IsEnabled").ShouldBe("false");
        item.Attribute("IsVisible").ShouldBe("false");
    }

    [Fact]
    public async Task ToolbarItem_WithoutAPlacement_IsPrimary()
    {
        // Act
        var item = await SingleControl.RenderAsync(typeof(ToolbarItem), new Dictionary<string, object?> { [nameof(ToolbarItem.Text)] = "Add" });

        // Assert
        new ToolbarItem().Placement.ShouldBe(ToolbarItemPlacement.Primary);
        item.Attributes.Keys.ShouldBe(["Text"]);
    }

    [Fact]
    public async Task ToolbarItem_Click_RunsOnClick()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<ToolbarPage>().Build();
        await app.StartAsync(host);

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("ToolbarItem").Events["click"], "click", null);

        // Assert
        host.Errors.ShouldBeEmpty();
        host.LastTree.Descendants().ShouldContain(node => node.Content == "Taps: 1");
    }
}
