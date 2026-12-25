using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class TabViewTests
{
    [Theory]
    [InlineData(TabViewStyle.VerticalPage, "VerticalPage")]
    [InlineData(TabViewStyle.HorizontalPage, "HorizontalPage")]
    public async Task Style_IsSent(TabViewStyle style, string expected)
    {
        // Act
        var tabView = await SingleControl.RenderAsync(typeof(TabView), new() { [nameof(TabView.Style)] = style });

        // Assert
        tabView.Attribute(nameof(TabView.Style)).ShouldBe(expected);
        tabView.Attribute(nameof(TabView.SelectedIndex)).ShouldBe("0");
    }

    [Fact]
    public async Task Tab_WithoutParameters_SendsNone()
    {
        // Act
        var tab = await SingleControl.RenderAsync(typeof(Tab), []);

        // Assert
        tab.Attributes.ShouldBeEmpty();
    }

    [Fact]
    public async Task Tab_SendsItsTitleAndBackground()
    {
        // Act
        var plain = await SingleControl.RenderAsync(typeof(Tab), new()
        {
            [nameof(Tab.Title)] = "Laps",
            [nameof(Tab.BackgroundColor)] = Colors.DarkRed,
        });
        var brushed = await SingleControl.RenderAsync(typeof(Tab), new()
        {
            [nameof(Tab.BackgroundColor)] = Colors.DarkRed,
            [nameof(Tab.Background)] = new SolidColorBrush(Colors.Black),
        });

        // Assert
        plain.Attribute(nameof(Tab.Title)).ShouldBe("Laps");
        plain.Attribute(nameof(Tab.Background)).ShouldBe("#8B0000FF");
        brushed.Attribute(nameof(Tab.Background)).ShouldBe("#000000FF");
    }

    [Fact]
    public async Task Selected_TellsThePage()
    {
        // Arrange
        var selected = new List<int>();
        await using var app = CreateApp(selected);
        var host = new RecordingHost();
        await app.StartAsync(host);
        var tabView = host.LastTree.Single(nameof(TabView));

        // Act
        await app.DispatchEventAsync(tabView.Events["selected"], "selected", "2");

        // Assert
        selected.ShouldBe([2]);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("two")]
    [InlineData(null)]
    public async Task Selected_ThatIsNoIndex_IsIgnored(string? index)
    {
        // Arrange
        var selected = new List<int>();
        await using var app = CreateApp(selected);
        var host = new RecordingHost();
        await app.StartAsync(host);
        var tabView = host.LastTree.Single(nameof(TabView));

        // Act
        await app.DispatchEventAsync(tabView.Events["selected"], "selected", index);

        // Assert
        selected.ShouldBeEmpty();
        host.Errors.ShouldBeEmpty();
    }

    private static WatchiousApp CreateApp(List<int> selected)
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent<TabView>(0);
            builder.AddComponentParameter(1, nameof(TabView.SelectedIndexChanged), EventCallback.Factory.Create<int>(selected, selected.Add));
            builder.CloseComponent();
        };
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        appBuilder.Services.AddSingleton(content);
        return appBuilder.Build();
    }
}
