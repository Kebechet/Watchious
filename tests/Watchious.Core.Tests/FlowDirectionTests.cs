using System.Xml.Linq;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// https://github.com/Kebechet/Watchious/issues/127
public class FlowDirectionTests
{
    [Fact]
    public async Task Start_WithoutAFlowDirection_LeavesItToTheWatch()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(_ => { });

        // Act
        await app.StartAsync(host);

        // Assert
        Direction(host, "NavigationStack").ShouldBeNull();
        Direction(host, "Page").ShouldBeNull();
    }

    [Fact]
    public async Task Theme_ChangedWhileTheAppRuns_TurnsTheWholeApp()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(theme => theme.FlowDirection = FlowDirection.RightToLeft);
        await app.StartAsync(host);
        var first = Direction(host, "NavigationStack");
        var theme = app.Services.GetRequiredService<WatchiousTheme>();

        // Act
        theme.FlowDirection = FlowDirection.LeftToRight;
        var changed = Direction(host, "NavigationStack");
        theme.FlowDirection = FlowDirection.MatchParent;

        // Assert
        first.ShouldBe("RightToLeft");
        changed.ShouldBe("LeftToRight");
        Direction(host, "NavigationStack").ShouldBeNull();
        Direction(host, "Page").ShouldBeNull();
    }

    [Fact]
    public async Task Page_ChangedWhileItIsOpen_TurnsOnlyItself()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(_ => { });
        await app.StartAsync(host);
        var page = app.Services.GetRequiredService<TitledPageState>().Page.ShouldNotBeNull();

        // Act
        page.FlowDirection = FlowDirection.RightToLeft;
        var changed = Direction(host, "Page");
        page.FlowDirection = FlowDirection.MatchParent;

        // Assert
        changed.ShouldBe("RightToLeft");
        Direction(host, "Page").ShouldBeNull();
        Direction(host, "NavigationStack").ShouldBeNull();
    }

    // The host library brings it to every app through the manifest merger, whatever template the app was made from.
    [Fact]
    public void WearOSHost_LetsAndroidLayOutTheAppFromRightToLeft()
    {
        // Arrange
        var manifest = XDocument.Load(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "platforms", "WearOS", "host", "src", "main", "AndroidManifest.xml"));
        XNamespace android = "http://schemas.android.com/apk/res/android";

        // Act
        var supportsRtl = manifest.Root!.Element("application")!.Attribute(android + "supportsRtl");

        // Assert
        supportsRtl!.Value.ShouldBe("true");
    }

    [Theory]
    [InlineData("linear 0 0 1 0.5 #FF0000FF 0 #0000FFFF 1", "linear 1 0 0 0.5")]
    [InlineData("radial 0.2 0.1 0.5 #FF0000FF 0 #0000FFFF 1", "radial 0.8 0.1 0.5")]
    [InlineData("#FF0000FF", "#FF0000FF")]
    public async Task Preview_TurnsAGradientAround_ButNoColor(string background, string expected)
    {
        // Arrange
        var host = new GoldenHost("A gradient");
        await using var app = CreateApp(theme => theme.FlowDirection = FlowDirection.RightToLeft);
        await app.StartAsync(host);
        using var page = new PreviewPage("watchos");
        foreach (var batch in GoldenFile.Parse(host.Text))
        {
            page.Apply(batch.Patches).ShouldBeNull();
        }

        // Act
        var drawn = page.Evaluate($$"""
            [...nodes.values()].filter((node) => node.type === 'Page').map((node) => {
                node.attributes.set('Background', '{{background}}');
                const { shape, color, numbers } = backgroundOf(node);
                return numbers ? [shape, ...numbers].join(' ') : color;
            })[0]
            """);

        // Assert
        drawn.ShouldBe(expected);
    }

    [Theory]
    [InlineData("Resume", false)]
    [InlineData("5.2 km", false)]
    [InlineData("18.01", false)]
    [InlineData("استأنف", true)]
    [InlineData("5 كم", true)]
    [InlineData("שלום", true)]
    public void Preview_ReadsATextsOwnDirection(string text, bool isRightToLeft)
    {
        // Arrange
        using var page = new PreviewPage("wearos");

        // Act
        var result = page.Evaluate($"String(startsRightToLeft('{text}'))");

        // Assert
        result.ShouldBe(isRightToLeft ? "true" : "false");
    }

    private static WatchiousApp CreateApp(Action<WatchiousTheme> configure)
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<TitledPage>().ConfigureTheme(configure);
        builder.Services.AddSingleton(new TitledPageState());
        return builder.Build();
    }

    private static string? Direction(RecordingHost host, string type)
    {
        return host.LastTree.Single(type).Attributes.GetValueOrDefault("FlowDirection");
    }
}
