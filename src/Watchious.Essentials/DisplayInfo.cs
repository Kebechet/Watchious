namespace Watchious.Essentials;

/// <summary>The screen of the watch, as in MAUI.</summary>
/// <remarks>
/// What a control's WidthRequest and HeightRequest take (a dp on Wear OS, a point on watchOS) is Density pixels. MAUI's
/// orientation, rotation and refresh rate say nothing useful about a watch.
/// </remarks>
/// <param name="Width">How wide the screen is, in pixels.</param>
/// <param name="Height">How high the screen is, in pixels.</param>
/// <param name="Density">How many pixels a point (watchOS) or dp (Wear OS) has.</param>
public readonly record struct DisplayInfo(double Width, double Height, double Density)
{
    // Google's breakpoint between small and large round watches (https://developer.android.com/training/wearables/compose/screen-size).
    // It splits the Apple Watches too: the highest small one, 44 mm, has 224 points, and the lowest large one, 45 mm, 242.
    private const double LargeScreenHeight = 225;

    /// <summary>Whether it is a small watch or a large one.</summary>
    public ScreenSize ScreenSize => Height < LargeScreenHeight * Density ? ScreenSize.Small : ScreenSize.Large;
}

/// <summary>How much room the screen has, for a page that shows less on a small watch.</summary>
public enum ScreenSize
{
    /// <summary>Below 225 dp on Wear OS; an Apple Watch of 40 to 44 mm.</summary>
    Small,

    /// <summary>From 225 dp on Wear OS; an Apple Watch of 45 mm and up.</summary>
    Large,
}
