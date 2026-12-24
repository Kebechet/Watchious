namespace Watchious.Essentials;

// As in MAUI, Width and Height are in pixels. What a control's WidthRequest and HeightRequest take (a dp on Wear OS, a point on
// watchOS) is Density pixels. MAUI's orientation, rotation and refresh rate say nothing useful about a watch.
public readonly record struct DisplayInfo(double Width, double Height, double Density)
{
    // Google's breakpoint between small and large round watches (https://developer.android.com/training/wearables/compose/screen-size).
    // It splits the Apple Watches too: the highest small one, 44 mm, has 224 points, and the lowest large one, 45 mm, 242.
    private const double LargeScreenHeight = 225;

    public ScreenSize ScreenSize => Height < LargeScreenHeight * Density ? ScreenSize.Small : ScreenSize.Large;
}

// For a page that shows less on a small watch.
public enum ScreenSize
{
    // Below 225 dp on Wear OS; an Apple Watch of 40 to 44 mm.
    Small,

    // From 225 dp on Wear OS; an Apple Watch of 45 mm and up.
    Large,
}
