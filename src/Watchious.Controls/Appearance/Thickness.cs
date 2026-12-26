using System.Globalization;

namespace Watchious.Controls;

/// <summary>MAUI's Thickness, for a Margin or a Padding: the space at each side.</summary>
/// <remarks>
/// In markup Margin="8" is the same space at every side, Margin="@(new(8, 4))" is 8 at the left and right and 4 above and
/// below. Less than 0 counts as 0. In a right-to-left layout (FlowDirection) Left is at the right side and Right at the left
/// one.
/// </remarks>
public readonly record struct Thickness(double Left, double Top, double Right, double Bottom)
{
    /// <summary>The same space on all four sides.</summary>
    /// <param name="uniformSize">The space on each side.</param>
    public Thickness(double uniformSize)
        : this(uniformSize, uniformSize, uniformSize, uniformSize)
    {
    }

    /// <summary>One space on the left and the right, and one on the top and the bottom.</summary>
    /// <param name="horizontalSize">The space on the left and on the right.</param>
    /// <param name="verticalSize">The space on the top and on the bottom.</param>
    public Thickness(double horizontalSize, double verticalSize)
        : this(horizontalSize, verticalSize, horizontalSize, verticalSize)
    {
    }

    /// <summary>A number alone is the space on all four sides: Padding="8".</summary>
    /// <param name="uniformSize">The space on each side.</param>
    public static implicit operator Thickness(double uniformSize)
    {
        return new Thickness(uniformSize);
    }

    // "left top right bottom", or null for no space at all.
    internal string? ToProtocol()
    {
        double[] sides = [Side(Left), Side(Top), Side(Right), Side(Bottom)];
        return sides.All(side => side == 0)
            ? null
            : string.Join(' ', sides.Select(side => side.ToString(CultureInfo.InvariantCulture)));
    }

    // Compose refuses a negative padding, and no host could draw infinity or NaN.
    private static double Side(double value)
    {
        return double.IsFinite(value) ? Math.Max(value, 0) : 0;
    }
}
