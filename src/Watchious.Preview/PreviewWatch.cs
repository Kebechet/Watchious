using System.Globalization;
using System.Reflection;
using System.Text.Json;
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

// Missing is what a real watch doesn't have. For an emulator's or a simulator's gaps there is the simulated one.
internal enum FeatureSource
{
    Simulated,
    Watch,
    Missing,
}

// The watch that a run of the app is on: a frame of the preview page, which can change, or a live host's own screen.
internal sealed class PreviewWatch(PreviewPlatform platform, PreviewScreen screen)
{
    private PreviewScreen _screen = screen;
    private PreviewSettings _settings = PreviewSettings.Default;

    public PreviewWatch(PreviewPlatform platform)
        : this(platform, PreviewScreen.Default(platform))
    {
    }

    public PreviewPlatform Platform => platform;

    public PreviewDevice Device { get; init; } = PreviewDevice.Default(platform);

    // The one that draws the app in live mode. Null in the preview.
    public LiveWatch? Live { get; init; }

    // Shows a web page on the computer. Null in an app's tests.
    public Action<Uri>? OpenInBrowser { get; init; }

    // Null for this computer's own.
    public CultureInfo? Language { get; init; }

    // The notifications that wait for their time. They outlive a run of the app, as on a watch.
    public NotificationSchedule NotificationSchedule { get; init; } = NewSchedule();

    public PreviewStorage Storage { get; init; } = PreviewStorage.Shared;

    // With the app's name and version (Watchious.Sdk).
    public Assembly? AppAssembly { get; init; } = Assembly.GetEntryAssembly();

    // The app project's folder Simulation: the user's routes and the phone's answers.
    public string? SimulationDirectory { get; init; }

    public PreviewRoutes Routes => new(SimulationDirectory);

    // The watch in a page's or a live host's address: platform, the screen, languages and, from a page, its settings.
    public static PreviewWatch Parse(
        IQueryCollection query,
        NotificationSchedule notificationSchedule,
        string simulationDirectory,
        Action<Uri>? openInBrowser = null,
        LiveWatch? live = null,
        PreviewDevice? device = null)
    {
        var platform = query["platform"] == "watchos" ? PreviewPlatform.watchOS : PreviewPlatform.WearOS;
        return new PreviewWatch(platform, PreviewScreen.Parse(query, platform))
        {
            Live = live,
            OpenInBrowser = openInBrowser,
            Device = device ?? PreviewDevice.Default(platform),
            Language = ParseLanguage(query["languages"]),
            Settings = PreviewSettings.Parse(query),
            NotificationSchedule = notificationSchedule,
            SimulationDirectory = simulationDirectory,
        };
    }

    public static NotificationSchedule NewSchedule()
    {
        return new NotificationSchedule(new PreviewNotificationList());
    }

    // The user's languages in their order, such as de-DE,sk-SK from a live host, or the one picked on the page.
    public static CultureInfo? ParseLanguage(string? languages)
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

    // What the page's controls say, and in live mode the watch itself (LiveSession).
    public PreviewSettings Settings
    {
        get => _settings;
        set
        {
            var previous = _settings;
            if (previous == value)
            {
                return;
            }

            _settings = value;
            SettingsChanged?.Invoke(previous);
        }
    }

    // With the settings before.
    public event Action<PreviewSettings>? SettingsChanged;

    // JSON for the page beside the watch, which shows what a live host can't, such as a notification (simulation.js).
    public event Action<byte[]>? PageMessage;

    // By the app.
    public event Action<HapticFeedback>? HapticPlayed;

    // By the names that LiveWatch has.
    public FeatureSource Find(string feature)
    {
        if (Live is null || Settings.IsSimulated)
        {
            return FeatureSource.Simulated;
        }

        return Live.Has(feature) ? FeatureSource.Watch : Device.IsVirtual ? FeatureSource.Simulated : FeatureSource.Missing;
    }

    public void OnHapticPlayed(HapticFeedback feedback)
    {
        HapticPlayed?.Invoke(feedback);
    }

    public void SendToPage(object message)
    {
        PageMessage?.Invoke(JsonSerializer.SerializeToUtf8Bytes(message));
    }
}
