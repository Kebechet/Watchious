using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Shapes;

/// <summary>A part of a ring, such as how much of a goal is reached. MAUI has none.</summary>
/// <remarks>
/// Its angles are those of a clock's hand: 0 is at the top, 90 at three o'clock.
/// <code>
/// &lt;Arc SweepAngle="@(360 * progress)" Stroke="Colors.Red" StrokeThickness="12" StrokeLineCap="PenLineCap.Round"
///      WidthRequest="100" HeightRequest="100" /&gt;
/// </code>
/// </remarks>
public sealed class Arc : Shape
{
    /// <summary>Where it starts, in degrees clockwise from the top.</summary>
    [Parameter]
    public double StartAngle { get; set; }

    /// <summary>How long it is, in degrees: clockwise, or the other way round when it is less than 0. 360 is the whole ring.</summary>
    [Parameter, EditorRequired]
    public double SweepAngle { get; set; }

    private protected override string ToGeometry()
    {
        var start = double.IsFinite(StartAngle) ? StartAngle : 0;
        var sweep = double.IsNaN(SweepAngle) ? 0 : Math.Clamp(SweepAngle, -360, 360);
        return $"arc {Number(start)} {Number(sweep)}";
    }
}
