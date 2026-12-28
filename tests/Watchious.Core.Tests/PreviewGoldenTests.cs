using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class PreviewGoldenTests
{
    public static MatrixTheoryData<string, string> Pages => new(["wearos", "watchos"], GoldenFile.Names);

    [Theory]
    [MemberData(nameof(Pages))]
    public void Preview_BecomesTheRecordedTree(string platform, string name)
    {
        // Arrange
        using var page = new PreviewPage(platform);

        foreach (var batch in GoldenFile.Parse(GoldenFile.Read(name)))
        {
            // Act
            var failure = page.Apply(batch.Patches);

            // Assert
            if (batch.Tree.Count == 0)
            {
                failure.ShouldNotBeNull();
            }
            else
            {
                failure.ShouldBeNull();
                page.Tree.Split('\n').ShouldBe(batch.Tree);
            }
        }

        page.Warnings.ShouldBeEmpty();
    }

    // The steps of GoldenNativePartsPage.razor.
    [Theory]
    [InlineData(1, "Meter|Mark \u00d73", false)]
    [InlineData(2, "Meter|Mark \u00d72", false)]
    [InlineData(3, "Meter|Mark", true)]
    [InlineData(5, "Meter|Mark", true)]
    [InlineData(6, "Meter|Mark", false)]
    [InlineData(7, "Meter|Mark", false)]
    public void NativeView_ShowsItsNameAndItsParts_AndFillsTheScreenOnlyAlone(int steps, string text, bool fillsScreen)
    {
        // Act
        using var page = PreviewPage.OpenGolden("wearos", "native-parts", steps);

        // Assert
        const string Box = "[...nodes.values()].find(node => node.type === 'NativeView').element";
        page.Evaluate($"{Box}.textContent.replaceAll('\\n', '|')").ShouldBe(text);
        page.Evaluate($"String({Box}.classList.contains('fills-screen'))").ShouldBe(fillsScreen ? "true" : "false");
    }

    [Theory]
    [InlineData("watchos", "false")]
    [InlineData("wearos", "true")]
    public async Task NowPlayingView_FillsAnAppleWatch_AndIsNotOnAWearOSWatch(string platform, string isHidden)
    {
        // Arrange
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        builder.Services.AddSingleton<RenderFragment>(tree =>
        {
            tree.OpenComponent<Apple.NowPlayingView>(0);
            tree.CloseComponent();
        });
        await using var app = builder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        using var page = new PreviewPage(platform);

        // Act
        foreach (var batch in host.RawBatches)
        {
            page.Apply(batch).ShouldBeNull();
        }

        // Assert
        const string View = "[...nodes.values()].find(node => node.type === 'Apple.NowPlayingView').element";
        page.Evaluate($"String({View}.hidden)").ShouldBe(isHidden);
        page.Evaluate($"String({View}.classList.contains('fills-screen'))").ShouldBe(isHidden is "true" ? "false" : "true");
    }
}
