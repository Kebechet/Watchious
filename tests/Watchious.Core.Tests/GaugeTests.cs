using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.Core.Tests.Pages;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

public class GaugeTests
{
    [Fact]
    public async Task Gauge_SendsItsRangeLabelsAndStyle()
    {
        // Act
        var gauge = await SingleControl.RenderAsync(typeof(Gauge), new Dictionary<string, object?>
        {
            [nameof(Gauge.Value)] = 120d,
            [nameof(Gauge.From)] = 40d,
            [nameof(Gauge.Through)] = 180d,
            [nameof(Gauge.Text)] = "Heart rate",
            [nameof(Gauge.CurrentValueText)] = "120",
            [nameof(Gauge.MinimumText)] = "40",
            [nameof(Gauge.MaximumText)] = "180",
            [nameof(Gauge.Style)] = GaugeStyle.Circular,
        });

        // Assert
        gauge.Attribute("Value").ShouldBe("120");
        gauge.Attribute("From").ShouldBe("40");
        gauge.Attribute("Through").ShouldBe("180");
        gauge.Attribute("Text").ShouldBe("Heart rate");
        gauge.Attribute("CurrentValueText").ShouldBe("120");
        gauge.Attribute("MinimumText").ShouldBe("40");
        gauge.Attribute("MaximumText").ShouldBe("180");
        gauge.Attribute("Style").ShouldBe("Circular");
    }

    [Theory]
    [InlineData(250, "20")]
    [InlineData(-5, "10")]
    [InlineData(double.NaN, "10")]
    public async Task Gauge_KeepsTheValueInTheRange(double value, string sent)
    {
        // Act
        var gauge = await SingleControl.RenderAsync(typeof(Gauge), new Dictionary<string, object?>
        {
            [nameof(Gauge.Value)] = value,
            [nameof(Gauge.From)] = 10d,
            [nameof(Gauge.Through)] = 20d,
        });

        // Assert
        gauge.Attribute("Value").ShouldBe(sent);
    }

    [Fact]
    public async Task Gauge_ThroughBelowFrom_Throws()
    {
        // Arrange
        RenderFragment content = builder =>
        {
            builder.OpenComponent<Gauge>(0);
            builder.AddAttribute(1, nameof(Gauge.From), 10d);
            builder.AddAttribute(2, nameof(Gauge.Through), 0d);
            builder.CloseComponent();
        };
        var errors = new RecordingErrorHandler();
        var appBuilder = WatchiousApp.CreateBuilder().UseWatchiousApp<FragmentPage>();
        appBuilder.Services.AddSingleton(content);
        appBuilder.Services.AddSingleton<IWatchiousErrorHandler>(errors);
        await using var app = appBuilder.Build();

        // Act
        await app.StartAsync(new RecordingHost());

        // Assert
        errors.Exceptions.ShouldHaveSingleItem().ShouldBeOfType<ArgumentOutOfRangeException>().ParamName.ShouldBe("Through");
    }
}
