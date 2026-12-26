namespace Watchious.Controls;

/// <summary>The theme's colors for a control or a page: BackgroundColor="ThemeColors.Primary".</summary>
/// <remarks>
/// They follow the theme (ITheme), also when it changes while the app runs. A color the theme doesn't set is the platform's
/// own. Only the watch knows that one, so these have no red, green and blue here.
/// </remarks>
public static class ThemeColors
{
    /// <summary>The app's accent color: buttons, switched on toggles and progress.</summary>
    public static Color Primary { get; } = new(nameof(Primary));

    /// <summary>Text and icons on Primary.</summary>
    public static Color OnPrimary { get; } = new(nameof(OnPrimary));

    /// <summary>What lies on the page and holds content: a List's rows on watchOS, a toggle or text field.</summary>
    public static Color Surface { get; } = new(nameof(Surface));

    /// <summary>The theme's Error.</summary>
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
