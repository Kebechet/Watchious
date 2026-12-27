using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Shapes;

/// <summary>A straight line between two points, from the control's top left. It shows with a Stroke.</summary>
/// <remarks>
/// <code>
/// &lt;Line X2="80" Stroke="Colors.Gray" StrokeThickness="2" /&gt;
/// </code>
/// </remarks>
public sealed class Line : Shape
{
    /// <summary>How far to the right the line starts.</summary>
    [Parameter]
    public double X1 { get; set; }

    /// <summary>How far down the line starts.</summary>
    [Parameter]
    public double Y1 { get; set; }

    /// <summary>How far to the right the line ends.</summary>
    [Parameter]
    public double X2 { get; set; }

    /// <summary>How far down the line ends.</summary>
    [Parameter]
    public double Y2 { get; set; }

    private protected override string ToGeometry()
    {
        var line = new PathGeometry();
        line.MoveTo(new Point(X1, Y1));
        line.LineTo(new Point(X2, Y2));
        return line.ToProtocol();
    }
}
