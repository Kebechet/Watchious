using System.Numerics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Shouldly;
using Watchious.Controls;
using Watchious.Controls.Graphics;
using Watchious.Hosting;
using Xunit;

namespace Watchious.Core.Tests;

// What a GraphicsView sends of a drawing (RecordingCanvas.cs). How the hosts draw it is in the golden file "graphics".
public class GraphicsViewTests
{
    private const string Pen = "1 Butt Miter 10 0";

    [Fact]
    public async Task GraphicsView_SendsItsSizeAndTheSteps()
    {
        // Arrange
        var drawable = new Drawing((canvas, _) => canvas.DrawLine(1, 2, 30, 40));

        // Act
        var node = await SingleControl.RenderAsync(typeof(GraphicsView), new()
        {
            [nameof(GraphicsView.Drawable)] = drawable,
            [nameof(GraphicsView.WidthRequest)] = 120.5,
        });

        // Assert
        node.Attributes["Drawing"].ShouldBe($"120.5 100\nline\t\t#FFFFFFFF\t{Pen}\tpath EvenOdd 1 2 30 40 M 1 2 L 30 40");
        node.Attributes["WidthRequest"].ShouldBe("120.5");
    }

    [Fact]
    public void Draw_GetsTheSizeOfThePicture()
    {
        // Arrange
        var size = default(RectF);

        // Act
        var recorded = RecordingCanvas.Record(new Drawing((_, dirtyRect) => size = dirtyRect), 80, 60);

        // Assert
        size.ShouldBe(new RectF(0, 0, 80, 60));
        size.Center.ShouldBe(new PointF(40, 30));
        recorded.ShouldBe("80 60");
    }

    [Fact]
    public void Record_WithoutADrawable_IsEmpty()
    {
        // Act
        var recorded = RecordingCanvas.Record(null, 80, 60);

        // Assert
        recorded.ShouldBe("80 60");
    }

    [Fact]
    public void Fill_SendsItsBrush()
    {
        // Act
        var steps = Record(canvas =>
        {
            canvas.FillColor = ThemeColors.Primary;
            canvas.Alpha = 0.5f;
            canvas.FillRectangle(1, 2, 3, 4);
            canvas.Alpha = 1;
            canvas.SetFillPaint(new LinearGradientBrush([new GradientStop(Colors.Red, 0), new GradientStop(Colors.Blue, 1)]), new RectF(5, 6, 7, 8));
            canvas.FillRectangle(1, 2, 3, 4);
            canvas.FillColor = Colors.Lime;
            canvas.FillPath(new PathF().MoveTo(0, 0).LineTo(5, 0), WindingMode.EvenOdd);
        });

        // Assert
        steps.ShouldBe(
        [
            "fill\t0.5\tPrimary\t\tpath Nonzero 1 2 4 6 M 1 2 L 4 2 L 4 6 L 1 6 Z",
            "fill\t\tlinear 0 0 1 1 #FF0000FF 0 #0000FFFF 1\t5 6 7 8\tpath Nonzero 1 2 4 6 M 1 2 L 4 2 L 4 6 L 1 6 Z",
            "fill\t\t#00FF00FF\t\tpath EvenOdd 0 0 5 0 M 0 0 L 5 0",
        ]);
    }

    [Fact]
    public void Line_SendsItsPen()
    {
        // Act
        var steps = Record(canvas =>
        {
            canvas.StrokeColor = Colors.Red;
            canvas.StrokeSize = 4;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.StrokeLineJoin = LineJoin.Bevel;
            canvas.MiterLimit = 3;
            canvas.StrokeDashPattern = [2, 1, 0.5f];
            canvas.StrokeDashOffset = 0.5f;
            canvas.DrawLine(0, 0, 9, 0);
            canvas.StrokeSize = 0;
            canvas.DrawLine(0, 0, 9, 0);
        });

        // Assert
        steps.ShouldBe(["line\t\t#FF0000FF\t4 Round Bevel 3 2 8 4 2 8 4 2\tpath EvenOdd 0 0 9 0 M 0 0 L 9 0"]);
    }

    [Theory]
    [InlineData(new float[] { })]
    [InlineData(new float[] { 0, 0 })]
    [InlineData(new float[] { 2, -1 })]
    [InlineData(new[] { float.NaN, 1 })]
    public void Line_WithoutAUsablePattern_IsWhole(float[] pattern)
    {
        // Act
        var steps = Record(canvas =>
        {
            canvas.StrokeDashPattern = pattern;
            canvas.DrawLine(0, 0, 9, 0);
        });

        // Assert
        steps.ShouldBe([$"line\t\t#FFFFFFFF\t{Pen}\tpath EvenOdd 0 0 9 0 M 0 0 L 9 0"]);
    }

    [Theory]
    // MAUI's angles: 0 is at three o'clock and 90 at twelve.
    [InlineData(90, 0, true, 90)]
    [InlineData(90, 0, false, -270)]
    [InlineData(0, 180, true, 180)]
    [InlineData(-30, 210, true, 120)]
    [InlineData(90, -126, true, 216)]
    [InlineData(90, 90, true, 0)]
    [InlineData(90, -270, true, 360)]
    [InlineData(0, 360, false, -360)]
    public void Arc_GoesFromOneAngleToTheOther(double start, double end, bool clockwise, double expected)
    {
        // Act
        var sweep = PathF.Sweep(start, end, clockwise);

        // Assert
        sweep.ShouldBe(expected);
    }

    [Fact]
    public void Arc_StartsAtTheTopAt90Degrees()
    {
        // Act
        var steps = Record(canvas =>
        {
            canvas.DrawArc(0, 0, 40, 40, 90, 0, clockwise: true, closed: false);
            canvas.FillArc(0, 0, 40, 40, 90, 0, clockwise: true);
        });

        // Assert
        steps.ShouldBe(
        [
            $"line\t\t#FFFFFFFF\t{Pen}\tpath EvenOdd 20 0 40 20 M 20 0 C 31.046 0 40 8.954 40 20",
            "fill\t\t#FFFFFFFF\t\tpath Nonzero 20 0 40 20 M 20 0 C 31.046 0 40 8.954 40 20 Z",
        ]);
    }

    [Fact]
    public void RoundedRectangle_HasARadiusOfAtMostHalfItsSide()
    {
        // Act
        var steps = Record(canvas => canvas.FillRoundedRectangle(0, 0, 40, 20, 99));

        // Assert
        steps.Single().ShouldEndWith(
            "M 10 0 L 30 0 C 35.523 0 40 4.477 40 10 C 40 15.523 35.523 20 30 20 L 10 20 C 4.477 20 0 15.523 0 10 C 0 4.477 4.477 0 10 0 Z");
    }

    [Fact]
    public void Path_WithoutAStart_StartsAtItsFirstPoint()
    {
        // Arrange
        var line = new PathF().LineTo(3, 4).LineTo(5, 6);
        var curve = new PathF().QuadTo(3, 3, 6, 0);
        var empty = new PathF();
        empty.Close();

        // Act
        var steps = Record(canvas =>
        {
            canvas.DrawPath(line);
            canvas.DrawPath(curve);
            canvas.DrawPath(empty);
        });

        // Assert
        steps.Select(step => step.Split('\t')[^1]).ShouldBe(
        [
            "path EvenOdd 3 4 5 6 M 3 4 L 5 6",
            "path EvenOdd 3 0 6 3 M 3 3 C 3 3 4 2 6 0",
            "path EvenOdd 0 0 0 0",
        ]);
    }

    [Fact]
    public void Text_SendsItsPlaceAndFont()
    {
        // Act
        var steps = Record(canvas =>
        {
            canvas.DrawString("12\n30", 50, 20, HorizontalAlignment.Center);
            canvas.FontColor = Colors.Red;
            canvas.FontSize = 20;
            canvas.Font = Font.DefaultBold;
            canvas.DrawString("Two\r\nlines\tand more", 1, 2, 80, 40, HorizontalAlignment.Right, VerticalAlignment.Bottom);
            canvas.Font = new Font("Bebas");
            canvas.DrawString("Own", 0, 0, HorizontalAlignment.Left);
            canvas.DrawString("", 0, 0, HorizontalAlignment.Left);
            canvas.DrawString("No room", 0, 0, 0, 40, HorizontalAlignment.Left, VerticalAlignment.Top);
        });

        // Assert
        steps.ShouldBe(
        [
            "text\t\t#FFFFFFFF\t12 400\t\t50 20 Center\t12 30",
            "text\t\t#FF0000FF\t20 700\t\t1 2 80 40 Right Bottom\tTwo\u2028lines and more",
            "text\t\t#FF0000FF\t20 400\tBebas\t0 0 Left\tOwn",
        ]);
    }

    [Fact]
    public void RestoreState_BringsBackWhatWasSaved()
    {
        // Arrange
        var hasRestored = new List<bool>();

        // Act
        var steps = Record(canvas =>
        {
            canvas.FillColor = Colors.Red;
            canvas.SaveState();
            canvas.FillColor = Colors.Blue;
            canvas.Rotate(90, 50, 50);
            canvas.ClipRectangle(0, 0, 10, 10);
            hasRestored.Add(canvas.RestoreState());
            hasRestored.Add(canvas.RestoreState());
            canvas.FillPath(new PathF());
        });

        // Assert
        hasRestored.ShouldBe([true, false]);
        steps.ShouldBe(
        [
            "save",
            "transform\t0 1 -1 0 100 0",
            "clip\tpath Nonzero 0 0 10 10 M 0 0 L 10 0 L 10 10 L 0 10 Z",
            "restore",
            "fill\t\t#FF0000FF\t\tpath Nonzero 0 0 0 0",
        ]);
    }

    [Fact]
    public void SaveState_IsRestoredAtTheEnd()
    {
        // Act
        var steps = Record(canvas => canvas.SaveState());

        // Assert
        steps.ShouldBe(["save", "restore"]);
    }

    [Fact]
    public void Transform_KeepsItsSmallNumbers()
    {
        // Act
        var steps = Record(canvas =>
        {
            canvas.Scale(2, 0.5f);
            canvas.Translate(-3, 4.25f);
            canvas.ConcatenateTransform(Matrix3x2.CreateScale(0.000123f));
        });

        // Assert
        steps.ShouldBe(["transform\t2 0 0 0.5 0 0", "transform\t1 0 0 1 -3 4.25", "transform\t0.000123 0 0 0.000123 0 0"]);
    }

    [Fact]
    public async Task Invalidate_DrawsAgain()
    {
        // Arrange
        var host = new RecordingHost();
        await using var app = WatchiousApp.CreateBuilder().UseWatchiousApp<InvalidatedPage>().Build();
        await app.StartAsync(host);
        await app.SettleAsync(Task.CompletedTask);

        // Act
        var page = InvalidatedPage.Current!;
        page.Text = "1";
        await Task.Run(page.Invalidate, TestContext.Current.CancellationToken);
        await app.SettleAsync(Task.CompletedTask);

        // Assert
        host.Read(tree => tree.Single("GraphicsView").Attributes["Drawing"]).ShouldEndWith("\t1");
    }

    // graphics.golden has four batches.
    [Theory]
    [InlineData("wearos")]
    [InlineData("watchos")]
    public void Preview_KnowsEveryStep(string platform)
    {
        // Arrange
        using var page = PreviewPage.OpenGolden(platform, "graphics", steps: 4);

        // Assert
        page.Warnings.ShouldBeEmpty();
    }

    [Fact]
    public void Preview_WarnsAboutAnUnknownStep()
    {
        // Arrange
        using var page = PreviewPage.OpenGolden("wearos", "graphics", steps: 1);

        // Act
        page.Evaluate("""
            const drawn = [...nodes.values()].find((node) => node.type === 'GraphicsView');
            drawn.attributes.set('Drawing', '40 40\nshadow\t3\nsave');
            renderDrawing(drawn);
            'drawn'
            """);

        // Assert
        page.Warnings.ShouldContain("shadow");
    }

    private static string[] Record(Action<ICanvas> draw)
    {
        return RecordingCanvas.Record(new Drawing((canvas, _) => draw(canvas)), 100, 100).Split('\n')[1..];
    }

    private sealed class Drawing(Action<ICanvas, RectF> draw) : IDrawable
    {
        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            draw(canvas, dirtyRect);
        }
    }

    public sealed class InvalidatedPage : ComponentBase, IDrawable
    {
        private GraphicsView? _view;

        public InvalidatedPage()
        {
            Current = this;
        }

        public static InvalidatedPage? Current { get; private set; }

        public string Text { get; set; } = "0";

        public void Invalidate()
        {
            _view!.Invalidate();
        }

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.DrawString(Text, 0, 0, HorizontalAlignment.Left);
        }

        protected override void BuildRenderTree(RenderTreeBuilder builder)
        {
            builder.OpenComponent<GraphicsView>(0);
            builder.AddComponentParameter(1, nameof(GraphicsView.Drawable), this);
            builder.AddComponentReferenceCapture(2, view => _view = (GraphicsView)view);
            builder.CloseComponent();
        }
    }
}
