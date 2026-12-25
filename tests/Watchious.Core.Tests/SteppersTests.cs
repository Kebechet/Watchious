using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class SteppersTests
{
    [Fact]
    public async Task Slider_ByDefault_HasTenStepsFromZeroToOne()
    {
        // Act
        var slider = await SingleControl.RenderAsync(typeof(Slider), []);

        // Assert
        slider.Attribute("Value").ShouldBe("0");
        slider.Attribute("Minimum").ShouldBe("0");
        slider.Attribute("Maximum").ShouldBe("1");
        slider.Attribute("Step").ShouldBe("0.1");
    }

    [Fact]
    public async Task SlidersStep_ByDefault_IsATenthOfTheRange()
    {
        // Act
        var slider = await SingleControl.RenderAsync(typeof(Slider), new() { ["Minimum"] = -50.0, ["Maximum"] = 50.0 });

        // Assert
        slider.Attribute("Step").ShouldBe("10");
    }

    [Fact]
    public async Task Stepper_ByDefault_CountsToAHundred()
    {
        // Act
        var stepper = await SingleControl.RenderAsync(typeof(Stepper), []);

        // Assert
        stepper.Attribute("Value").ShouldBe("0");
        stepper.Attribute("Minimum").ShouldBe("0");
        stepper.Attribute("Maximum").ShouldBe("100");
        stepper.Attribute("Increment").ShouldBe("1");
    }

    [Theory]
    [InlineData(-1, "2")]
    [InlineData(5, "5")]
    [InlineData(20, "10")]
    [InlineData(double.NaN, "2")]
    public async Task Value_IsKeptWithinTheRange(double value, string expected)
    {
        // Arrange
        var parameters = new Dictionary<string, object?> { ["Value"] = value, ["Minimum"] = 2.0, ["Maximum"] = 10.0 };

        // Act
        var slider = await SingleControl.RenderAsync(typeof(Slider), parameters);
        var stepper = await SingleControl.RenderAsync(typeof(Stepper), parameters);

        // Assert
        slider.Attribute("Value").ShouldBe(expected);
        stepper.Attribute("Value").ShouldBe(expected);
    }

    // As at first, when the page doesn't know the range yet.
    [Fact]
    public async Task RangeOfOneValue_IsFine()
    {
        // Act
        var slider = await SingleControl.RenderAsync(typeof(Slider), new() { ["Value"] = 3.0, ["Minimum"] = 3.0, ["Maximum"] = 3.0 });

        // Assert
        slider.Attribute("Value").ShouldBe("3");
        slider.Attribute("Step").ShouldBe("1");
    }

    [Theory]
    [InlineData("Slider", "Maximum", -1)]
    [InlineData("Slider", "Step", 0)]
    [InlineData("Slider", "Step", double.PositiveInfinity)]
    [InlineData("Stepper", "Maximum", -1)]
    [InlineData("Stepper", "Increment", -1)]
    public async Task ImpossibleRangeOrStep_ReportsTheError(string control, string parameter, double value)
    {
        // Arrange
        var errors = new RecordingErrorHandler();
        var builder = WatchiousApp.CreateBuilder();
        builder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        builder.Services.AddSingleton<RenderFragment>(content =>
        {
            content.OpenComponent(0, control == "Slider" ? typeof(Slider) : typeof(Stepper));
            content.AddComponentParameter(1, parameter, value);
            content.CloseComponent();
        });
        await using var app = builder.UseWatchiousApp<FragmentPage>().Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().ShouldBeOfType<ArgumentOutOfRangeException>().ParamName.ShouldBe(parameter);
    }

    [Theory]
    [InlineData("4", "4", "4 of 10")]
    [InlineData("25", "10", "10 of 10")]
    [InlineData("NaN", "3", "3 of 10")]
    public async Task Changed_UpdatesTheBoundValueWithinTheRange(string changedTo, string expected, string expectedText)
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<SteppersPage>().Build();
        await app.StartAsync(host);

        // Act
        await app.DispatchEventAsync(host.LastTree.Single("Slider").Events["changed"], "changed", changedTo);
        await app.DispatchEventAsync(host.LastTree.Single("Stepper").Events["changed"], "changed", changedTo);

        // Assert
        host.LastTree.Single("Slider").Attribute("Value").ShouldBe(expected);
        host.LastTree.Single("Stepper").Attribute("Value").ShouldBe(expected);
        host.LastTree.Single("Stepper").VisibleChildren.ShouldHaveSingleItem().Content.ShouldBe(expectedText);
        host.Errors.ShouldBeEmpty();
    }
}
