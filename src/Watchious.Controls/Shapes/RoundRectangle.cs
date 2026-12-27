using Microsoft.AspNetCore.Components;

namespace Watchious.Controls.Shapes;

/// <summary>A rectangle with round corners.</summary>
/// <remarks>
/// <code>
/// &lt;RoundRectangle CornerRadius="8" Stroke="ThemeColors.Primary" StrokeThickness="2" WidthRequest="60" HeightRequest="30" /&gt;
/// </code>
/// </remarks>
public sealed class RoundRectangle : Shape
{
    /// <summary>The radius of all corners, or of each one. It is never more than fits into the shape.</summary>
    [Parameter]
    public CornerRadius CornerRadius { get; set; }

    private protected override string ToGeometry()
    {
        return CornerRadius.ToGeometry();
    }
}
