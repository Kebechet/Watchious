using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class ThemeTests
{
    [Fact]
    public async Task Start_ThemeWithoutColors_SendsNone()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(_ => { });

        // Act
        await app.StartAsync(host);

        // Assert
        Stack(host).Attributes.ShouldBeEmpty();
    }

    [Fact]
    public async Task Start_ThemeWithColors_SendsThemWithReadableTextColors()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(theme =>
        {
            theme.Primary = Colors.Gold;
            theme.Surface = Colors.Navy;
            theme.Error = Colors.Pink;
            theme.UseDynamicColor = true;
        });

        // Act
        await app.StartAsync(host);

        // Assert
        host.Batches.Count.ShouldBe(1);
        Stack(host).Attributes.OrderBy(attribute => attribute.Key).ShouldBe(new Dictionary<string, string?>
        {
            ["Error"] = "#FFC0CBFF",
            ["OnError"] = "#000000FF",
            ["OnPrimary"] = "#000000FF",
            ["OnSurface"] = "#FFFFFFFF",
            ["Primary"] = "#FFD700FF",
            ["Surface"] = "#000080FF",
            ["UseDynamicColor"] = "true",
        });
    }

    [Fact]
    public async Task Start_ThemeWithOnPrimary_SendsTheAppsChoice()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(theme =>
        {
            theme.Primary = Colors.Gold;
            theme.OnPrimary = Colors.Navy;
        });

        // Act
        await app.StartAsync(host);

        // Assert
        Stack(host).Attribute("OnPrimary").ShouldBe("#000080FF");
    }

    [Fact]
    public async Task Theme_ChangedWhileTheAppRuns_ShowsAtOnce()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(theme => theme.Primary = Colors.Gold);
        await app.StartAsync(host);
        var theme = app.Services.GetRequiredService<WatchiousTheme>();

        // Act
        theme.Primary = Colors.Navy;
        theme.UseDynamicColor = true;

        // Assert
        Stack(host).Attribute("Primary").ShouldBe("#000080FF");
        Stack(host).Attribute("OnPrimary").ShouldBe("#FFFFFFFF");
        Stack(host).Attribute("UseDynamicColor").ShouldBe("true");
    }

    [Fact]
    public async Task Controls_WithThemeColors_SendTheirNames()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = CreateApp(_ => { }, builder =>
        {
            builder.OpenComponent<Button>(0);
            builder.AddComponentParameter(1, nameof(Button.Text), "Error");
            builder.AddComponentParameter(2, nameof(Button.BackgroundColor), ThemeColors.Error);
            builder.CloseComponent();
            builder.OpenComponent<Button>(3);
            builder.AddComponentParameter(4, nameof(Button.Text), "Fade");
            builder.AddComponentParameter(5, nameof(Button.Background), new LinearGradientBrush([new(Colors.Black, 0), new(ThemeColors.Surface, 1)]));
            builder.CloseComponent();
        });

        // Act
        await app.StartAsync(host);

        // Assert
        host.Button("Error").Attribute("Background").ShouldBe("Error");
        host.Button("Error").Attribute("TextColor").ShouldBe("OnError");
        host.Button("Fade").Attribute("Background").ShouldBe("linear 0 0 1 1 #000000FF 0 Surface 1");
        host.Button("Fade").Attribute("TextColor").ShouldBe("OnSurface");
    }

    [Fact]
    public void ThemeColors_AreNoOtherColor()
    {
        // Assert
        ThemeColors.Primary.ShouldBe(ThemeColors.Primary);
        ThemeColors.Primary.ShouldNotBe(ThemeColors.Error);
        ThemeColors.Primary.ShouldNotBe(Colors.Black);
        ThemeColors.Primary.ToString().ShouldBe("[Color: ThemeColors.Primary]");
    }

    [Fact]
    public void Theme_SetToAThemeColor_Throws()
    {
        // Arrange
        var theme = new WatchiousTheme();

        // Act
        var set = () => theme.Primary = ThemeColors.Error;

        // Assert
        set.ShouldThrow<ArgumentException>().Message.ShouldContain("Primary");
        theme.PageBackgroundColor = ThemeColors.Surface;
        theme.PageBackgroundColor.ShouldBe(ThemeColors.Surface);
    }

    private static WatchiousApp CreateApp(Action<WatchiousTheme> configure, RenderFragment? content = null)
    {
        var builder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>().ConfigureTheme(configure);
        builder.Services.AddSingleton(content ?? (_ => { }));
        return builder.Build();
    }

    private static UiNode Stack(RecordingHost host)
    {
        return host.LastTree.Single("NavigationStack");
    }
}
