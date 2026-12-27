namespace Watchious.Controls.Shapes;

/// <summary>A rectangle.</summary>
/// <remarks>
/// <code>
/// &lt;Rectangle Fill="Colors.Orange" WidthRequest="40" HeightRequest="8" /&gt;
/// </code>
/// </remarks>
public sealed class Rectangle : Shape
{
    private protected override string ToGeometry()
    {
        return new CornerRadius(0).ToGeometry();
    }
}
