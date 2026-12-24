namespace Watchious.Controls;

// The theme's colors for a control or a page: BackgroundColor="ThemeColors.Primary". They follow the theme (ITheme), also when it
// changes while the app runs. A color the theme doesn't set is the platform's own. Only the watch knows that one, so these have
// no red, green and blue here.
public static class ThemeColors
{
    // The app's accent color: buttons, switched on toggles and progress.
    public static Color Primary { get; } = new(nameof(Primary));

    // Text and icons on Primary.
    public static Color OnPrimary { get; } = new(nameof(OnPrimary));

    // What lies on the page and holds content: a List's rows on watchOS, a toggle or text field.
    public static Color Surface { get; } = new(nameof(Surface));

    public static Color Error { get; } = new(nameof(Error));

    internal static Color OnSurface { get; } = new(nameof(OnSurface));

    internal static Color OnError { get; } = new(nameof(OnError));

    // The color of a text on one of them; null for a color that isn't the theme's.
    internal static Color? On(Color color)
    {
        return color.ThemeName switch
        {
            nameof(Primary) => OnPrimary,
            nameof(OnPrimary) => Primary,
            nameof(Surface) => OnSurface,
            nameof(OnSurface) => Surface,
            nameof(Error) => OnError,
            nameof(OnError) => Error,
            _ => null,
        };
    }
}
