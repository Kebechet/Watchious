using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Charts;

/// <summary>A line across the whole chart, such as a daily goal: at a Y from left to right, or at an X from the top to the bottom.</summary>
public sealed class RuleMark : ChartMark
{
    /// <summary>Where a line from the top to the bottom is.</summary>
    [Parameter]
    public object? X { get; set; }

    /// <summary>Where a line from left to right is.</summary>
    [Parameter]
    public object? Y { get; set; }

    /// <summary>What it says, in small letters beside it.</summary>
    [Parameter]
    public string? Text { get; set; }

    /// <summary>What the line is drawn with. Without it the theme's Primary.</summary>
    [Parameter]
    public Brush? Stroke { get; set; }

    /// <summary>How wide the line is.</summary>
    [Parameter]
    public double StrokeThickness { get; set; } = 1;

    /// <summary>Makes it a dashed line: the lengths of a dash, a gap, the next dash and so on, each a multiple of StrokeThickness.</summary>
    [Parameter]
    public IReadOnlyList<double>? StrokeDashArray { get; set; }

    internal override MarkData Read()
    {
        return new MarkData(MarkKind.Rule, [new MarkValue(X, Y)], Stroke, StrokeThickness) { Dashes = StrokeDashArray, Text = Text };
    }
}
