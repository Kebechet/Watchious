using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Watchious.Navigation;
using Xunit;

namespace Watchious.Core.Tests;

public class SectionTests
{
    [Fact]
    public async Task Section_HasItsRowsBetweenHeaderAndFooter()
    {
        // Act
        var section = await RenderAsync<Section>(new()
        {
            [nameof(Section.Header)] = "Today",
            [nameof(Section.Footer)] = "Since midnight",
            [nameof(Section.ChildContent)] = Text("Run"),
        });

        // Assert
        section.Children.Select(child => child.Type).ShouldBe(["SectionHeader", UiNode.TextType, "SectionFooter"]);
        Texts(section).ShouldBe(["Today", "Run", "Since midnight"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Section_WithoutATextHasNoHeaderAndFooter(string? text)
    {
        // Act
        var section = await RenderAsync<Section>(new() { [nameof(Section.Header)] = text, [nameof(Section.Footer)] = text });

        // Assert
        section.Children.ShouldBeEmpty();
    }

    [Fact]
    public async Task HeaderContentAndFooterContent_WinOverTheTexts()
    {
        // Act
        var section = await RenderAsync<Section>(new()
        {
            [nameof(Section.Header)] = "Text",
            [nameof(Section.HeaderContent)] = Text("Header"),
            [nameof(Section.Footer)] = "Text",
            [nameof(Section.FooterContent)] = Text("Footer"),
        });

        // Assert
        Texts(section).ShouldBe(["Header", "Footer"]);
    }

    [Fact]
    public async Task ChildContentOfALabeledContent_WinsOverItsValue()
    {
        // Act
        var row = await RenderAsync<LabeledContent>(new() { [nameof(LabeledContent.Value)] = "Text", [nameof(LabeledContent.ChildContent)] = Text("Content") });

        // Assert
        row.Attributes.ShouldNotContainKey(nameof(LabeledContent.Value));
        Texts(row).ShouldBe(["Content"]);
    }

    [Theory]
    [InlineData(null, "Detail 7")]
    [InlineData(8, "Detail 8")]
    public async Task TapOnANavigationLink_OpensItsPage(int? id, string shown)
    {
        // Arrange
        var parameters = id is null ? null : new Dictionary<string, object?> { ["Id"] = id };
        RenderFragment content = builder =>
        {
            builder.OpenComponent<NavigationLink>(0);
            builder.AddComponentParameter(1, nameof(NavigationLink.Route), "/detail/7");
            builder.AddComponentParameter(2, nameof(NavigationLink.Parameters), parameters);
            builder.CloseComponent();
        };
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>().AddRoute<DetailPage>("/detail/{Id:int}");
        appBuilder.Services.AddSingleton(content);
        await using var app = appBuilder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);

        // Act
        await app.DispatchEventAsync(host.LastTree.Single(nameof(NavigationLink)).Events["click"], "click", null);

        // Assert
        app.Services.GetRequiredService<INavigation>().Stack.ShouldBe(["/", "/detail/7"]);
        host.LastTree.Descendants().Last(node => node.Type == "Page").Single("Label").Content.ShouldBe(shown);
        host.Errors.ShouldBeEmpty();
    }

    private static IEnumerable<string?> Texts(UiNode node)
    {
        return node.Descendants().Where(child => child.Type == UiNode.TextType).Select(child => child.Text);
    }

    private static RenderFragment Text(string text)
    {
        return builder => builder.AddContent(0, text);
    }

    private static Task<UiNode> RenderAsync<TControl>(Dictionary<string, object?> parameters)
        where TControl : IComponent
    {
        return SingleControl.RenderAsync(typeof(TControl), parameters);
    }
}
