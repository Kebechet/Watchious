namespace Watchious.Controls.Shapes;

/// <summary>An ellipse, or a circle when it is as wide as high.</summary>
/// <remarks>
/// <code>
/// &lt;Ellipse Fill="Colors.Red" WidthRequest="12" HeightRequest="12" /&gt;
/// </code>
/// </remarks>
public sealed class Ellipse : Shape
{
    private protected override string ToGeometry()
    {
        return "ellipse";
    }
}
