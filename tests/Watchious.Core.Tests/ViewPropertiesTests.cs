using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// What every control has (View.cs). GoldenTests has each of these on each control.
public class ViewPropertiesTests
{
    public static TheoryData<string> Views => [.. GoldenEveryViewPage.Views.Keys];

    [Theory]
    [MemberData(nameof(Views))]
    public async Task UnchangedProperties_AreNotSent(string name)
    {
        // Act
        var control = await RenderAsync(GoldenEveryViewPage.Views[name], []);

        // Assert
        string[] shared =
        [
            nameof(View.HorizontalOptions), nameof(View.VerticalOptions), nameof(View.Margin), nameof(VStack.Padding), nameof(View.WidthRequest),
            nameof(View.HeightRequest), nameof(View.MinimumWidthRequest), nameof(View.MinimumHeightRequest), nameof(View.IsVisible),
            nameof(View.IsEnabled), nameof(View.Opacity), nameof(View.InputTransparent), nameof(View.Background), "TextColor",
        ];
        control.Attributes.Keys.Intersect(shared).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(8, 8, 8, 8, "8 8 8 8")]
    [InlineData(1, 2.5, 0, 4, "1 2.5 0 4")]
    [InlineData(-3, 2, double.NaN, double.PositiveInfinity, "0 2 0 0")]
    [InlineData(0, 0, 0, 0, null)]
    [InlineData(-1, -1, -1, -1, null)]
    public async Task Margin_IsSentAsLeftTopRightBottom(double left, double top, double right, double bottom, string? expected)
    {
        // Act
        var label = await RenderAsync(typeof(Label), new() { [nameof(View.Margin)] = new Thickness(left, top, right, bottom) });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(View.Margin)).ShouldBe(expected);
    }

    [Fact]
    public void Thickness_TakesMauisShortForms()
    {
        // Act
        Thickness uniform = 8;
        var twoSides = new Thickness(8, 4);

        // Assert
        uniform.ShouldBe(new Thickness(8, 8, 8, 8));
        twoSides.ShouldBe(new Thickness(8, 4, 8, 4));
    }

    [Theory]
    [InlineData(1.5, null)]
    [InlineData(1, null)]
    [InlineData(double.NaN, null)]
    [InlineData(0.25, "0.25")]
    [InlineData(0, "0")]
    [InlineData(-1, "0")]
    public async Task Opacity_IsSentBetween0And1(double opacity, string? expected)
    {
        // Act
        var label = await RenderAsync(typeof(Label), new() { [nameof(View.Opacity)] = opacity });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(View.Opacity)).ShouldBe(expected);
    }

    // MAUI's -1 stands for no size.
    [Theory]
    [InlineData(40.5, "40.5")]
    [InlineData(-1, null)]
    [InlineData(double.NaN, null)]
    public async Task WidthRequest_IsSentWhenItIsASize(double width, string? expected)
    {
        // Act
        var label = await RenderAsync(typeof(Label), new() { [nameof(View.WidthRequest)] = width });

        // Assert
        label.Attributes.GetValueOrDefault(nameof(View.WidthRequest)).ShouldBe(expected);
    }

    [Fact]
    public async Task Background_WinsOverBackgroundColor()
    {
        // Arrange
        var brush = new SolidColorBrush(Colors.Red);

        // Act
        var label = await RenderAsync(typeof(Label), new() { [nameof(View.Background)] = brush, [nameof(View.BackgroundColor)] = Colors.Blue });

        // Assert
        label.Attribute(nameof(View.Background)).ShouldBe("#FF0000FF");
        label.Attributes.ShouldNotContainKey("TextColor");
    }

    [Theory]
    [InlineData("#FF0000", "#FFFFFFFF")]
    [InlineData("#483D8B", "#FFFFFFFF")]
    [InlineData("#FFD700", "#000000FF")]
    [InlineData("#FFFFFF", "#000000FF")]
    [InlineData("#33FFFFFF", "#FFFFFFFF")]
    public async Task ButtonsText_CanBeReadOnItsBackground(string background, string expected)
    {
        // Act
        var button = await RenderAsync(typeof(Button), new() { [nameof(View.BackgroundColor)] = Color.FromArgb(background) });

        // Assert
        button.Attribute("TextColor").ShouldBe(expected);
    }

    [Fact]
    public async Task TextOnAGradient_CanBeReadOnEachOfItsColors()
    {
        // Arrange
        var brush = new LinearGradientBrush([new(Colors.White, 0), new(Colors.OrangeRed, 1)]);

        // Act
        var button = await RenderAsync(typeof(Button), new() { [nameof(View.Background)] = brush });

        // Assert
        button.Attribute("TextColor").ShouldBe("#000000FF");
    }

    private static async Task<UiNode> RenderAsync(Type type, Dictionary<string, object> parameters)
    {
        RenderFragment content = builder =>
        {
            builder.OpenComponent(0, type);
            builder.AddMultipleAttributes(1, parameters);
            builder.CloseComponent();
        };
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        appBuilder.Services.AddSingleton(content);
        await using var app = appBuilder.Build();
        var host = new RecordingHost();
        await app.StartAsync(host);
        host.Errors.ShouldBeEmpty();
        var control = host.LastTree.Descendants().Last(node => node.Type is not ("#text" or "Page" or "NavigationStack"));
        control.Type.Split('.')[^1].ShouldBe(type.Name);
        return control;
    }
}
