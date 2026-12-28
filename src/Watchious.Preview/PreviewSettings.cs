using System.Globalization;
using Microsoft.AspNetCore.Http;
using Watchious.Essentials;

namespace Watchious.Preview;

// What the controls of the preview's and live mode's page say about the watch and its user, beside the screen.
internal sealed record PreviewSettings
{
    // By the names that the controls have (data-setting in simulation.html) and the page's address uses.
    private static readonly Dictionary<string, Setting> Settings = new()
    {
        ["ambient"] = Flag(settings => settings.IsAmbient, (settings, value) => settings with { IsAmbient = value }),
        ["accessibility"] = new(
            settings => settings.Accessibility == PreviewAccessibility.None ? "" : settings.Accessibility.ToString().Replace(" ", "", StringComparison.Ordinal),
            (settings, text) => settings with { Accessibility = ParseAccessibility(text) ?? settings.Accessibility }),
        ["permissions"] = Choice(settings => settings.PermissionAnswer, (settings, value) => settings with { PermissionAnswer = value }),
        ["battery"] = Number(0, 100, settings => settings.BatteryPercent, (settings, value) => settings with { BatteryPercent = value }),
        ["charging"] = Flag(settings => settings.IsCharging, (settings, value) => settings with { IsCharging = value }),
        ["powerSaving"] = Flag(settings => settings.IsPowerSaving, (settings, value) => settings with { IsPowerSaving = value }),
        ["heat"] = Choice(settings => settings.ThermalState, (settings, value) => settings with { ThermalState = value }),
        ["online"] = Flag(settings => settings.IsOnline, (settings, value) => settings with { IsOnline = value }),
        ["app"] = Choice(settings => settings.AppState, (settings, value) => settings with { AppState = value }),
        ["worn"] = Flag(settings => settings.IsWorn, (settings, value) => settings with { IsWorn = value }),
        ["buttons"] = Number(0, 3, settings => settings.HardwareButtonCount, (settings, value) => settings with { HardwareButtonCount = value }),
        ["speed"] = Number(0, 40, settings => settings.Speed, (settings, value) => settings with { Speed = value }),
        ["heartRate"] = Number(0, 220, settings => settings.HeartRate, (settings, value) => settings with { HeartRate = value }),
        ["gpx"] = new(settings => settings.Route, (settings, text) => settings with { Route = text }),
        ["gps"] = Flag(settings => settings.IsPositionFound, (settings, value) => settings with { IsPositionFound = value }),
        ["strap"] = Flag(settings => settings.IsHeartRateStrapNear, (settings, value) => settings with { IsHeartRateStrapNear = value }),
        ["phone"] = Flag(settings => settings.IsPhoneInReach, (settings, value) => settings with { IsPhoneInReach = value }),
        ["phoneApp"] = Flag(settings => settings.IsPhoneAppInstalled, (settings, value) => settings with { IsPhoneAppInstalled = value }),
        ["simulated"] = Flag(settings => settings.IsSimulated, (settings, value) => settings with { IsSimulated = value }),
    };

    // What only a live host says, as the page's charger is always a wireless one that charges.
    private static readonly Dictionary<string, Setting> LiveSettings = new()
    {
        ["batteryState"] = Choice(settings => settings.BatteryState, (settings, value) => settings with { BatteryState = value }),
        ["powerSource"] = Choice(settings => settings.PowerSource, (settings, value) => settings with { PowerSource = value }),
    };

    public static PreviewSettings Default { get; } = new();

    public static IReadOnlyCollection<string> Names => Settings.Keys;

    // The dimmed always-on screen.
    public bool IsAmbient { get; init; }

    public PreviewAccessibility Accessibility { get; init; }

    // What the user answers when the app asks for a permission.
    public PermissionStatus PermissionAnswer { get; init; } = PermissionStatus.Granted;

    public int BatteryPercent { get; init; } = 80;

    public BatteryState BatteryState { get; init; } = BatteryState.Discharging;

    public BatteryPowerSource PowerSource { get; init; } = BatteryPowerSource.Battery;

    public bool IsCharging
    {
        get => PowerSource != BatteryPowerSource.Battery;
        init
        {
            BatteryState = value ? BatteryState.Charging : BatteryState.Discharging;
            PowerSource = value ? BatteryPowerSource.Wireless : BatteryPowerSource.Battery;
        }
    }

    public bool IsPowerSaving { get; init; }

    public ThermalState ThermalState { get; init; }

    public bool IsOnline { get; init; } = true;

    public AppState AppState { get; init; }

    public bool IsWorn { get; init; } = true;

    // The extra ones of IHardwareButtons.
    public int HardwareButtonCount { get; init; } = 2;

    // Of the user, in kilometres per hour.
    public int Speed { get; init; } = 5;

    // In beats per minute. 0 for the one that fits the speed.
    public int HeartRate { get; init; }

    // A name that PreviewRoutes has. Empty for the app's first one.
    public string Route { get; init; } = "";

    public bool IsPositionFound { get; init; } = true;

    // A Bluetooth one.
    public bool IsHeartRateStrapNear { get; init; } = true;

    public bool IsPhoneInReach { get; init; } = true;

    public bool IsPhoneAppInstalled { get; init; } = true;

    // Live mode only: what the page says also holds for what the watch could tell by itself (LiveSession).
    public bool IsSimulated { get; init; }

    public static PreviewSettings Parse(IQueryCollection query)
    {
        return Default.With(Names.Where(query.ContainsKey).ToDictionary(name => name, name => query[name].ToString()));
    }

    // Unchanged by a name that isn't a setting, and by a value that the setting can't have.
    public PreviewSettings With(IReadOnlyDictionary<string, string> values)
    {
        // The live host's last, as they are more exact than "charging".
        return Write(LiveSettings, Write(Settings, this));

        PreviewSettings Write(Dictionary<string, Setting> known, PreviewSettings settings)
        {
            return values.Aggregate(settings, (written, value) => known.TryGetValue(value.Key, out var setting) ? setting.Write(written, value.Value) : written);
        }
    }

    public Dictionary<string, string> ToValues()
    {
        return Settings.ToDictionary(setting => setting.Key, setting => setting.Value.Read(this));
    }

    // "ReduceMotion,HighContrast".
    private static PreviewAccessibility? ParseAccessibility(string names)
    {
        return names.Length == 0 ? PreviewAccessibility.None : Enum.TryParse<PreviewAccessibility>(names, out var accessibility) ? accessibility : null;
    }

    private static Setting Flag(Func<PreviewSettings, bool> read, Func<PreviewSettings, bool, PreviewSettings> write)
    {
        return new Setting(
            settings => read(settings) ? "true" : "false",
            (settings, text) => bool.TryParse(text, out var value) ? write(settings, value) : settings);
    }

    private static Setting Choice<TEnum>(Func<PreviewSettings, TEnum> read, Func<PreviewSettings, TEnum, PreviewSettings> write)
        where TEnum : struct, Enum
    {
        return new Setting(
            settings => read(settings).ToString(),
            (settings, text) => Enum.TryParse<TEnum>(text, out var value) && Enum.IsDefined(value) ? write(settings, value) : settings);
    }

    private static Setting Number(int smallest, int largest, Func<PreviewSettings, int> read, Func<PreviewSettings, int, PreviewSettings> write)
    {
        return new Setting(
            settings => read(settings).ToString(CultureInfo.InvariantCulture),
            (settings, text) => int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var value) && value >= smallest && value <= largest
                ? write(settings, value)
                : settings);
    }

    private sealed record Setting(Func<PreviewSettings, string> Read, Func<PreviewSettings, string, PreviewSettings> Write);
}
