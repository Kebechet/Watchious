using System.Globalization;
using Microsoft.AspNetCore.Http;
using Watchious.Essentials;

namespace Watchious.Preview;

internal readonly record struct PreviewScreen(DisplayInfo Display, bool IsRound)
{
    // From a page's or a live host's address: width, height, density and isRound. A live host of an older version sends none.
    public static PreviewScreen Parse(IQueryCollection query, PreviewPlatform platform)
    {
        return Create(Number("width"), Number("height"), Number("density"), query["isRound"] == "true") ?? Default(platform);

        double Number(string name)
        {
            return double.TryParse(query[name], NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : 0;
        }
    }

    // Null for a screen that can't be.
    public static PreviewScreen? Create(double width, double height, double density, bool isRound)
    {
        return IsSize(width) && IsSize(height) && IsSize(density) ? new PreviewScreen(new(width, height, density), isRound) : null;
    }

    // The first of the page's watches (preview.js).
    public static PreviewScreen Default(PreviewPlatform platform)
    {
        return platform == PreviewPlatform.watchOS
            ? new PreviewScreen(new(416, 496, 2), IsRound: false)
            : new PreviewScreen(new(454, 454, 2), IsRound: true);
    }

    private static bool IsSize(double value)
    {
        return double.IsFinite(value) && value > 0;
    }
}

// The watch that a run of the app is on: a frame of the preview page, which can change, or a live host's own screen.
internal sealed class PreviewWatch(PreviewPlatform platform, PreviewScreen screen)
{
    private PreviewScreen _screen = screen;

    public PreviewWatch(PreviewPlatform platform)
        : this(platform, PreviewScreen.Default(platform))
    {
    }

    public PreviewPlatform Platform => platform;

    public PreviewScreen Screen
    {
        get => _screen;
        set
        {
            if (_screen == value)
            {
                return;
            }

            _screen = value;
            ScreenChanged?.Invoke();
        }
    }

    public event Action? ScreenChanged;
}
