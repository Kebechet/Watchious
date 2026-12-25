using System.Globalization;
using Microsoft.AspNetCore.Http;
using Watchious.Essentials;
using Watchious.Hosting;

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
    private bool _isAmbient;
    private PreviewAccessibility _accessibility;

    public PreviewWatch(PreviewPlatform platform)
        : this(platform, PreviewScreen.Default(platform))
    {
    }

    public PreviewPlatform Platform => platform;

    // Null for this computer's own.
    public CultureInfo? Language { get; init; }

    // The watch in a page's or a live host's address: platform, the screen, languages and, from a page, ambient, accessibility and
    // permissions.
    public static PreviewWatch Parse(IQueryCollection query)
    {
        var platform = query["platform"] == "watchos" ? PreviewPlatform.watchOS : PreviewPlatform.WearOS;
        return new PreviewWatch(platform, PreviewScreen.Parse(query, platform))
        {
            Language = ParseLanguage(query["languages"]),
            IsAmbient = query["ambient"] == "true",
            Accessibility = ParseAccessibility(query["accessibility"]) ?? PreviewAccessibility.None,
            PermissionAnswer = ParsePermissionAnswer(query["permissions"]) ?? PermissionStatus.Granted,
        };
    }

    // "ReduceMotion,HighContrast". Null for a name that isn't one.
    public static PreviewAccessibility? ParseAccessibility(string? names)
    {
        return string.IsNullOrEmpty(names) ? PreviewAccessibility.None : Enum.TryParse<PreviewAccessibility>(names, out var accessibility) ? accessibility : null;
    }

    // Null for a name that isn't a status.
    public static PermissionStatus? ParsePermissionAnswer(string? name)
    {
        return Enum.TryParse<PermissionStatus>(name, out var status) && Enum.IsDefined(status) ? status : null;
    }

    // The user's languages in their order, such as de-DE,sk-SK from a live host, or the one picked on the page.
    private static CultureInfo? ParseLanguage(string? languages)
    {
        var preferred = AppLanguages.Read(languages);
        var language = AppLanguages.Find(preferred, AppLanguages.All) ?? AppLanguages.Find(preferred, preferred);
        // The page's "sk" stands for a watch in sk-SK, which has its formats.
        return language is not null && language.IsNeutralCulture ? CultureInfo.CreateSpecificCulture(language.Name) : language;
    }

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

    // The page's switch for the always-on screen. A live host has none.
    public bool IsAmbient
    {
        get => _isAmbient;
        set
        {
            if (_isAmbient == value)
            {
                return;
            }

            _isAmbient = value;
            IsAmbientChanged?.Invoke();
        }
    }

    public event Action? IsAmbientChanged;

    // The page's switches for the accessibility settings. A live host doesn't tell its own.
    public PreviewAccessibility Accessibility
    {
        get => _accessibility;
        set
        {
            if (_accessibility == value)
            {
                return;
            }

            _accessibility = value;
            AccessibilityChanged?.Invoke();
        }
    }

    public event Action? AccessibilityChanged;

    // What the user answers when the app asks for a permission, picked on the page.
    public PermissionStatus PermissionAnswer { get; set; } = PermissionStatus.Granted;
}
