using Microsoft.AspNetCore.Components;
using Shouldly;
using Watchious.Controls;
using Watchious.Controls.Shapes;
using Xunit;
using Path = Watchious.Controls.Shapes.Path;

namespace Watchious.Core.Tests;

// What the shapes send, and how the preview draws them. All of it is in the golden file "shapes".
public class ShapeTests
{
    [Theory]
    [InlineData(typeof(Rectangle), "rectangle 0 0 0 0")]
    [InlineData(typeof(RoundRectangle), "rectangle 0 0 0 0")]
    [InlineData(typeof(Ellipse), "ellipse")]
    [InlineData(typeof(Arc), "arc 0 0")]
    [InlineData(typeof(Line), "path EvenOdd 0 0 0 0 M 0 0 L 0 0")]
    [InlineData(typeof(Path), "path EvenOdd 0 0 0 0")]
    public async Task Shape_AloneSendsOnlyItsForm(Type shape, string geometry)
    {
        // Act
        var node = await SingleControl.RenderAsync(shape, []);

        // Assert
        node.Type.ShouldBe("Shape");
        node.Attributes.ShouldBe(new Dictionary<string, string?> { ["Geometry"] = geometry }, ignoreOrder: true);
    }

    [Fact]
    public async Task Shape_SendsItsPen()
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(Ellipse), new()
        {
            [nameof(Shape.Fill)] = (Brush)Colors.Red,
            [nameof(Shape.Stroke)] = (Brush)ThemeColors.Primary,
            [nameof(Shape.StrokeThickness)] = 2.5,
            [nameof(Shape.StrokeDashArray)] = new double[] { 4, 2, 1 },
            [nameof(Shape.StrokeLineCap)] = PenLineCap.Round,
            [nameof(Shape.StrokeLineJoin)] = PenLineJoin.Bevel,
        });

        // Assert
        node.Attributes[nameof(Shape.Fill)].ShouldBe("#FF0000FF");
        node.Attributes[nameof(Shape.Stroke)].ShouldBe(ThemeColors.Primary.ToProtocol());
        node.Attributes[nameof(Shape.StrokeThickness)].ShouldBe("2.5");
        node.Attributes[nameof(Shape.StrokeDashArray)].ShouldBe("4 2 1 4 2 1");
        node.Attributes[nameof(Shape.StrokeLineCap)].ShouldBe("Round");
        node.Attributes[nameof(Shape.StrokeLineJoin)].ShouldBe("Bevel");
    }

    [Theory]
    [InlineData()]
    [InlineData(0.0, 0.0)]
    [InlineData(-1.0, 2.0)]
    [InlineData(double.NaN)]
    public async Task StrokeDashArray_WithoutALength_IsALineWithoutGaps(params double[] dashes)
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(Ellipse), new() { [nameof(Shape.StrokeDashArray)] = dashes });

        // Assert
        node.Attributes.ShouldNotContainKey(nameof(Shape.StrokeDashArray));
    }

    [Fact]
    public async Task CornerRadius_GoesClockwise()
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(RoundRectangle), new() { [nameof(RoundRectangle.CornerRadius)] = new CornerRadius(1, 2, 3, -4) });

        // Assert
        node.Attributes["Geometry"].ShouldBe("rectangle 1 2 0 3");
    }

    [Theory]
    [InlineData(-30, 90.12345, "arc -30 90.123")]
    [InlineData(0, 500, "arc 0 360")]
    [InlineData(0, double.NegativeInfinity, "arc 0 -360")]
    [InlineData(double.NaN, double.NaN, "arc 0 0")]
    public async Task Arc_IsAtMostTheWholeRing(double start, double sweep, string expected)
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(Arc), new() { [nameof(Arc.StartAngle)] = start, [nameof(Arc.SweepAngle)] = sweep });

        // Assert
        node.Attributes["Geometry"].ShouldBe(expected);
    }

    [Theory]
    // Absolute and relative points, more points after a command, and numbers without a space between them.
    [InlineData("M0 0 10 0 10 10Z", "path EvenOdd 0 0 10 10 M 0 0 L 10 0 L 10 10 Z")]
    [InlineData("m5,5 10,0 l0-10z", "path EvenOdd 5 -5 15 5 M 5 5 L 15 5 L 15 -5 Z")]
    [InlineData("M1.5.5H3h1V2v-1", "path EvenOdd 1.5 0.5 4 2 M 1.5 0.5 L 3 0.5 L 4 0.5 L 4 2 L 4 1")]
    [InlineData("M1e1,-1E-1L+2 3", "path EvenOdd 2 -0.1 10 3 M 10 -0.1 L 2 3")]
    // After Z a relative point starts where the closed part did.
    [InlineData("M10 10h5v5zm1 1h1", "path EvenOdd 10 10 15 15 M 10 10 L 15 10 L 15 15 Z M 11 11 L 12 11")]
    [InlineData("F1 M0 0L1 1", "path Nonzero 0 0 1 1 M 0 0 L 1 1")]
    [InlineData("F0M0 0L1 1", "path EvenOdd 0 0 1 1 M 0 0 L 1 1")]
    // The curve's middle is further up than its ends, but not as far as its control points.
    [InlineData("M0 0C0-10 10-10 10 0", "path EvenOdd 0 -7.5 10 0 M 0 0 C 0 -10 10 -10 10 0")]
    // S goes on from the curve before, and has no such point after another command.
    [InlineData("M0 0C0-10 10-10 10 0S20 10 20 0", "path EvenOdd 0 -7.5 20 7.5 M 0 0 C 0 -10 10 -10 10 0 C 10 10 20 10 20 0")]
    [InlineData("M0 0L10 0s10 10 10 0", "path EvenOdd 0 0 20 4.444 M 0 0 L 10 0 C 10 0 20 10 20 0")]
    [InlineData("M0 0Q15 30 30 0", "path EvenOdd 0 0 30 15 M 0 0 C 10 20 20 20 30 0")]
    [InlineData("M0 0Q15 30 30 0T60 0", "path EvenOdd 0 -15 60 15 M 0 0 C 10 20 20 20 30 0 C 40 -20 50 -20 60 0")]
    // Without a size an arc is a line, and to the same point there is none.
    [InlineData("M0 0A0 5 0 0 1 9 9", "path EvenOdd 0 0 9 9 M 0 0 L 9 9")]
    [InlineData("M4 4A5 5 0 0 1 4 4", "path EvenOdd 0 0 0 0 M 4 4")]
    public async Task Path_IsSentWithAbsolutePoints(string data, string expected)
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(Path), new() { [nameof(Path.Data)] = data });

        // Assert
        node.Attributes["Geometry"].ShouldBe(expected);
    }

    [Theory]
    // The upper half of a circle around (50, 50), the lower one, and one that has to grow to reach both points.
    [InlineData("M0 50A50 50 0 0 1 100 50", "0 0 100 50")]
    [InlineData("M0 50A50 50 0 0 0 100 50", "0 50 100 100")]
    [InlineData("M0 50A1 1 0 0 1 100 50", "0 0 100 50")]
    // A quarter, and the other three with the flags right before the next number.
    [InlineData("M50 0A50 50 0 0 1 100 50", "50 0 100 50")]
    [InlineData("M50 0a50 50 0 1050 50", "0 0 100 100")]
    // An ellipse that stands upright once it is turned.
    [InlineData("M0 -40A40 10 90 0 1 0 40", "0 -40 10 40")]
    public async Task Path_ArcsReachAsFarAsTheirEllipse(string data, string bounds)
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(Path), new() { [nameof(Path.Data)] = data });

        // Assert
        var expected = bounds.Split(' ').Select(double.Parse).ToList();
        var actual = node.Attributes["Geometry"]!.Split(' ')[2..6].Select(number => double.Parse(number, System.Globalization.CultureInfo.InvariantCulture)).ToList();
        actual.Zip(expected).ShouldAllBe(pair => Math.Abs(pair.First - pair.Second) < 0.05);
    }

    [Theory]
    [InlineData("L 10 10", "a path starts with M at position 0")]
    [InlineData("10 10", "a path starts with M at position 0")]
    [InlineData("M 10", "a number is missing at position 4")]
    [InlineData("M 10 10 X 5", "'X' isn't a command at position 8")]
    [InlineData("M 10 10 Z 5 5", "a command is missing after Z at position 10")]
    [InlineData("M 1 1 A 5 5 0 2 1 9 9", "0 or 1 is missing at position 14")]
    [InlineData("M 1 -", "a number is missing at position 4")]
    public void Path_ThatCannotBeRead_SaysWhere(string data, string problem)
    {
        // Act
        var parse = () => PathMarkup.Parse(data);

        // Assert
        parse.ShouldThrow<FormatException>().Message.ShouldBe($"The Data of a Path can't be read: {problem} of \"{data}\".");
    }

    [Fact]
    public async Task Line_GoesFromPointToPoint()
    {
        // Act
        var node = await SingleControl.RenderAsync(typeof(Line), new() { [nameof(Line.X1)] = 3.0, [nameof(Line.X2)] = 80.0, [nameof(Line.Y2)] = -5.0 });

        // Assert
        node.Attributes["Geometry"].ShouldBe("path EvenOdd 3 -5 80 0 M 3 0 L 80 -5");
    }

    [Fact]
    public void NoColor_IsNoBrush()
    {
        // Act
        Brush? brush = (Color?)null;

        // Assert
        brush.ShouldBeNull();
    }

    [Theory]
    // A line of 8 is within the size, so its middle is 4 from the edge.
    [InlineData("ellipse", 4, "M 20 4 A 16 16 0 0 1 20 36 A 16 16 0 0 1 20 4 Z")]
    [InlineData("arc 0 90", 4, "M 20 4 A 16 16 0 0 1 31.314 8.686 A 16 16 0 0 1 36 20")]
    [InlineData("arc 0 -90", 4, "M 20 4 A 16 16 0 0 0 8.686 8.686 A 16 16 0 0 0 4 20")]
    [InlineData("rectangle 0 12 0 0", 2, "M 2 2 L 28 2 A 10 10 0 0 1 38 12 L 38 38 L 2 38 L 2 2 Z")]
    [InlineData("path EvenOdd 0 0 10 20 M 0 0 L 10 20", 2, "M 0 0 L 10 20")]
    public void Preview_DrawsTheOutlineWithinTheSize(string geometry, double halfLine, string expected)
    {
        // Arrange
        using var page = new PreviewPage("wearos");

        // Act
        var outline = page.Evaluate($$"""
            outlineOf({ ...geometryOf({ type: 'Shape', attributes: new Map([['Geometry', '{{geometry}}']]) }), stretch: 'None' }, 40, 40, {{halfLine}})
            """);

        // Assert
        outline.ShouldBe(expected);
    }

    [Theory]
    [InlineData("None", "M 10 10 L 30 20")]
    [InlineData("Fill", "M 0 0 L 60 40")]
    [InlineData("Uniform", "M 0 5 L 60 35")]
    [InlineData("UniformToFill", "M -10 0 L 70 40")]
    public void Preview_FitsAPathIntoTheControl(string stretch, string expected)
    {
        // Arrange
        using var page = new PreviewPage("watchos");

        // Act
        var outline = page.Evaluate($$"""
            outlineOf({ ...geometryOf({ type: 'Shape', attributes: new Map([['Geometry', 'path EvenOdd 10 10 30 20 M 10 10 L 30 20']]) }), stretch: '{{stretch}}' }, 60, 40, 0)
            """);

        // Assert
        outline.ShouldBe(expected);
    }

    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Preview_KnowsEveryValueOfAShape(string platform)
    {
        // Arrange
        using var page = PreviewPage.OpenGolden(platform, "shapes", steps: 6);

        // Assert
        page.Warnings.ShouldBeEmpty();
    }
}
