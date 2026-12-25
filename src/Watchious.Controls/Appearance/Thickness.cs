using System.Globalization;

namespace Watchious.Controls;

// MAUI's Thickness, for a Margin or a Padding: the space at each side. In markup Margin="8" is the same space at every side,
// Margin="@(new(8, 4))" is 8 at the left and right and 4 above and below. Less than 0 counts as 0. In a right-to-left layout
// (FlowDirection.cs) Left is at the right side and Right at the left one.
public readonly record struct Thickness(double Left, double Top, double Right, double Bottom)
{
    public Thickness(double uniformSize)
        : this(uniformSize, uniformSize, uniformSize, uniformSize)
    {
    }

    public Thickness(double horizontalSize, double verticalSize)
        : this(horizontalSize, verticalSize, horizontalSize, verticalSize)
    {
    }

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
