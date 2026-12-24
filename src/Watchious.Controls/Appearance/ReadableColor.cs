namespace Watchious.Controls;

// The text color of a control whose background the app sets: each platform's own fits its own background only.
internal static class ReadableColor
{
    // What the Web Content Accessibility Guidelines ask for large text. Both watches write in white, so white wins over black
    // from there on, even if black would stand out more.
    private const double EnoughContrast = 3;

    // Null without a background.
    public static Color? On(Brush? background, Color? backgroundColor)
    {
        var colors = background?.Colors ?? [];
        if (colors.Count == 0 && backgroundColor is not null)
        {
            colors = [backgroundColor];
        }

        if (colors.Count == 0)
        {
            return null;
        }

        // Only the watch knows how bright a theme color is, so its text color decides for a whole gradient.
        var themeTextColor = colors.Select(ThemeColors.On).FirstOrDefault(color => color is not null);
        if (themeTextColor is not null)
        {
            return themeTextColor;
        }

        var whiteContrast = colors.Min(color => Contrast(1, Luminance(color)));
        var blackContrast = colors.Min(color => Contrast(Luminance(color), 0));
        return whiteContrast >= EnoughContrast || whiteContrast >= blackContrast ? Colors.White : Colors.Black;
    }

    private static double Contrast(double lighter, double darker)
    {
        return (lighter + 0.05) / (darker + 0.05);
    }

    // https://www.w3.org/TR/WCAG21/#dfn-relative-luminance, of the color on the watch's black.
    private static double Luminance(Color color)
    {
        return 0.2126 * Linear(color.Red * color.Alpha) + 0.7152 * Linear(color.Green * color.Alpha) + 0.0722 * Linear(color.Blue * color.Alpha);
    }

    private static double Linear(double component)
    {
        return component <= 0.04045 ? component / 12.92 : Math.Pow((component + 0.055) / 1.055, 2.4);
    }
}
