using Shouldly;
using Watchious.Essentials;
using Xunit;

namespace Watchious.Core.Tests;

// The height that Wear OS's altimeter makes of the air pressure.
public sealed class PressureAltitudeTests
{
    private readonly ManualClock _clock = new();

    [Theory]
    [InlineData(1013.25, 1012.89, 3)]
    [InlineData(1013.25, 1013.61, -3)]
    [InlineData(800, 799.7024, 3)]
    [InlineData(980, 980, 0)]
    public void Height_IsTheDifferenceToTheFirstSecond(double first, double second, double height)
    {
        // Arrange
        var altitude = new PressureAltitude(_clock);

        // Act
        var heights = new[] { Measure(altitude, first), Measure(altitude, second) };

        // Assert
        heights[0].ShouldBe([0]);
        heights[1].ShouldHaveSingleItem().ShouldBe(height, 0.02);
    }

    [Fact]
    public void Height_IsTheAverageOfASecond()
    {
        // Arrange
        var altitude = new PressureAltitude(_clock);
        Measure(altitude, 1000);

        // Act
        var heights = Measure(altitude, 1000.2, 999.8, 1000.1, 999.9, 1000, 1000);

        // Assert
        heights.ShouldHaveSingleItem().ShouldBe(0, 0.001);
    }

    // Over a second, the last one at its end.
    private List<double> Measure(PressureAltitude altitude, params double[] pressures)
    {
        double[] readings = pressures.Length == 1 ? [pressures[0], pressures[0]] : pressures;
        var heights = new List<double>();
        for (var i = 0; i < readings.Length; i++)
        {
            if (i > 0)
            {
                _clock.Advance(TimeSpan.FromSeconds(1) / (readings.Length - 1));
            }

            var height = altitude.Add(readings[i]);
            if (height is not null)
            {
                heights.Add(height.Value);
            }
        }

        return heights;
    }
}
