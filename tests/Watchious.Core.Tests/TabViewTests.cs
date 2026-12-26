using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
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

    // Its page doesn't bind the SelectedIndex.
    [Fact]
    public async Task Selected_StaysWhenThePageIsDrawnAnew()
    {
        // Arrange
        var selected = new List<int>();
        await using var app = CreateApp(selected);
        var host = new RecordingHost();
        await app.StartAsync(host);
        var tabView = host.LastTree.Single(nameof(TabView));

        // Act
        await app.DispatchEventAsync(tabView.Events["selected"], "selected", "2");
        await app.DispatchEventAsync(host.Button("Draw").Events["click"], "click", null);

        // Assert
        host.LastTree.Single(nameof(TabView)).Attribute(nameof(TabView.SelectedIndex)).ShouldBe("2");
    }

    [Fact]
    public async Task SelectedIndex_ThatThePageChanges_TurnsTheTabs()
    {
        // Arrange
        var selected = new List<int>();
        await using var app = CreateApp(selected);
        var host = new RecordingHost();
        await app.StartAsync(host);
        var tabView = host.LastTree.Single(nameof(TabView));
        await app.DispatchEventAsync(tabView.Events["selected"], "selected", "2");

        // Act
        await app.DispatchEventAsync(host.Button("Turn to the second").Events["click"], "click", null);

        // Assert
        host.LastTree.Single(nameof(TabView)).Attribute(nameof(TabView.SelectedIndex)).ShouldBe("1");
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
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<TabsPage>();
        appBuilder.Services.AddSingleton(selected);
        return appBuilder.Build();
    }

    private sealed class TabsPage : ComponentBase
    {
        private int _index;

        [Inject]
        public required List<int> Selected { get; set; }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<TabView>(0);
            builder.AddComponentParameter(1, nameof(TabView.SelectedIndex), _index);
            builder.AddComponentParameter(2, nameof(TabView.SelectedIndexChanged), EventCallback.Factory.Create<int>(Selected, Selected.Add));
            builder.CloseComponent();
            builder.OpenComponent<Button>(3);
            builder.AddComponentParameter(4, nameof(Button.Text), "Draw");
            builder.AddComponentParameter(5, nameof(Button.OnClick), EventCallback.Factory.Create(this, () => { }));
            builder.CloseComponent();
            builder.OpenComponent<Button>(6);
            builder.AddComponentParameter(7, nameof(Button.Text), "Turn to the second");
            builder.AddComponentParameter(8, nameof(Button.OnClick), EventCallback.Factory.Create(this, () => _index = 1));
            builder.CloseComponent();
        }
    }
}
