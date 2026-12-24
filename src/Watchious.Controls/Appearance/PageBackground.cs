namespace Watchious.Controls;

// A page's background as the hosts get it, in MAUI's order: the page's Background, its BackgroundColor, the theme's
// PageBackground, the theme's PageBackgroundColor. Null leaves the platform's black.
internal static class PageBackground
{
    public static string? Resolve(IPage? page, ITheme theme)
    {
        return Brush.ToProtocol(page?.Background, page?.BackgroundColor) ?? Brush.ToProtocol(theme.PageBackground, theme.PageBackgroundColor);
    }
}
