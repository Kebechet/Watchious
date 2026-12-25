using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class LayoutControlsTests
{
    [Theory]
    [InlineData("*,*", "1* 1*")]
    [InlineData("Auto, 2*, 80, 0.5*", "Auto 2* 80 0.5*")]
    [InlineData("auto,12.5", "Auto 12.5")]
    [InlineData("", null)]
    [InlineData(null, null)]
    public async Task ColumnDefinitions_AreWrittenAsInMaui(string? definitions, string? expected)
    {
        // Act
        var grid = await SingleControl.RenderAsync(typeof(Grid), new() { [nameof(Grid.ColumnDefinitions)] = definitions });

        // Assert
        grid.Attributes.GetValueOrDefault(nameof(Grid.ColumnDefinitions)).ShouldBe(expected);
    }

    [Theory]
    [InlineData("*,wide", "\"wide\"")]
    [InlineData("*,,*", "\"\"")]
    [InlineData("-20", "\"-20\"")]
    [InlineData("0*", "\"0*\"")]
    public async Task ColumnDefinitions_NotOfAGrid_SayWhatIsWrong(string definitions, string expected)
    {
        // Arrange
        RenderFragment content = builder =>
        {
            builder.OpenComponent<Grid>(0);
            builder.AddComponentParameter(1, nameof(Grid.ColumnDefinitions), definitions);
            builder.CloseComponent();
        };
        var handler = new RecordingErrorHandler();
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        appBuilder.Services.AddSingleton(content).AddSingleton<IWatchiousErrorHandler>(handler);
        await using var app = appBuilder.Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        handler.Exceptions.ShouldHaveSingleItem().ShouldBeOfType<FormatException>().Message.ShouldContain($"{expected} is neither Auto");
    }

    [Fact]
    public async Task Spacer_WithoutAMinLength_SendsNone()
    {
        // Act
        var spacer = await SingleControl.RenderAsync(typeof(Spacer), []);
        var atLeast = await SingleControl.RenderAsync(typeof(Spacer), new() { [nameof(Spacer.MinLength)] = 7.5 });

        // Assert
        spacer.Attributes.ShouldBeEmpty();
        atLeast.Attribute(nameof(Spacer.MinLength)).ShouldBe("7.5");
    }

    [Theory]
    [InlineData(Axes.Horizontal | Axes.Vertical, null)]
    [InlineData(Axes.Horizontal, "Horizontal")]
    [InlineData(Axes.Vertical, "Vertical")]
    public async Task ViewThatFits_SendsTheAxesThatAreNotTheDefault(Axes axes, string? expected)
    {
        // Act
        var view = await SingleControl.RenderAsync(typeof(ViewThatFits), new() { [nameof(ViewThatFits.Axes)] = axes });

        // Assert
        view.Attributes.GetValueOrDefault(nameof(ViewThatFits.Axes)).ShouldBe(expected);
    }
}
