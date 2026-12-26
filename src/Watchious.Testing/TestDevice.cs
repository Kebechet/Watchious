using Watchious.Essentials;
using Watchious.Preview;

namespace Watchious.Testing;

// What the watch APIs tell the app about the watch and its user. A change raises the app's events, as on a watch. A page that draws
// itself in answer to one may do so a moment later: WatchScreen.WaitForAsync.
public sealed class TestDevice
{
    private readonly Lock _lock = new();
    private PreviewSettings _settings = PreviewSettings.Default;
    private TestWatch? _watch;

    // IAppLifecycle.
    public AppState AppState
    {
        get => _settings.AppState;
        set => Change(settings => settings with { AppState = value });
    }

    // The dimmed always-on screen (IAmbientMode).
    public bool IsAmbient
    {
        get => _settings.IsAmbient;
        set => Change(settings => settings with { IsAmbient = value });
    }

    // What the user answers when the app asks for a permission. An answer stays, as on a watch.
    public PermissionStatus PermissionAnswer
    {
        get => _settings.PermissionAnswer;
        set => Change(settings => settings with { PermissionAnswer = value });
    }

    // IBattery's ChargeLevel, but from 0 to 100.
    public int BatteryPercent
    {
        get => _settings.BatteryPercent;
        set => Change(settings => settings with { BatteryPercent = Within(value, 100) });
    }

    public bool IsCharging
    {
        get => _settings.IsCharging;
        set => Change(settings => settings with { IsCharging = value });
    }

    public bool IsPowerSaving
    {
        get => _settings.IsPowerSaving;
        set => Change(settings => settings with { IsPowerSaving = value });
    }

    // IThermalStatus.
    public ThermalState ThermalState
    {
        get => _settings.ThermalState;
        set => Change(settings => settings with { ThermalState = value });
    }

    // IConnectivity, on Wear OS: an Apple Watch doesn't tell.
    public bool IsOnline
    {
        get => _settings.IsOnline;
        set => Change(settings => settings with { IsOnline = value });
    }

    // IOffBodySensor, on Wear OS.
    public bool IsWorn
    {
        get => _settings.IsWorn;
        set => Change(settings => settings with { IsWorn = value });
    }

    // How fast the user moves along the GpxRoute, in kilometres per hour, up to 40. The positions, the steps, the sensors and a workout
    // tell of the same walk, run or ride.
    public int Speed
    {
        get => _settings.Speed;
        set => Change(settings => settings with { Speed = Within(value, 40) });
    }

    // Of a workout and IHealthService.HeartRate, in beats per minute. 0 for one that fits the Speed.
    public int HeartRate
    {
        get => _settings.HeartRate;
        set => Change(settings => settings with { HeartRate = Within(value, 220) });
    }

    // The user's way: the name of a GPX file in the app project's Simulation folder, without ".gpx". Empty for the first one there, or else
    // a built-in round of 1 km.
    public string GpxRoute
    {
        get => _settings.Route;
        set => Change(settings => settings with { Route = value });
    }

    // Whether IGeolocation finds the watch, unlike indoors.
    public bool IsPositionFound
    {
        get => _settings.IsPositionFound;
        set => Change(settings => settings with { IsPositionFound = value });
    }

    // IPhoneMessaging.IsPhoneReachableAsync.
    public bool IsPhoneInReach
    {
        get => _settings.IsPhoneInReach;
        set => Change(settings => settings with { IsPhoneInReach = value });
    }

    // IPhoneMessaging.IsCompanionAppInstalledAsync.
    public bool IsPhoneAppInstalled
    {
        get => _settings.IsPhoneAppInstalled;
        set => Change(settings => settings with { IsPhoneAppInstalled = value });
    }

    // IAccessibilitySettings.
    public bool IsReduceMotionEnabled
    {
        get => Has(PreviewAccessibility.ReduceMotion);
        set => Change(PreviewAccessibility.ReduceMotion, value);
    }

    public bool IsReduceTransparencyEnabled
    {
        get => Has(PreviewAccessibility.ReduceTransparency);
        set => Change(PreviewAccessibility.ReduceTransparency, value);
    }

    public bool IsHighContrastEnabled
    {
        get => Has(PreviewAccessibility.HighContrast);
        set => Change(PreviewAccessibility.HighContrast, value);
    }

    public bool IsScreenReaderEnabled
    {
        get => Has(PreviewAccessibility.ScreenReader);
        set => Change(PreviewAccessibility.ScreenReader, value);
    }

    internal PreviewSettings Connect(TestWatch watch)
    {
        lock (_lock)
        {
            if (_watch is not null)
            {
                throw new InvalidOperationException("This TestDevice belongs to another TestWatch already.");
            }

            _watch = watch;
            return _settings;
        }
    }

    private static int Within(int value, int largest)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(value);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(value, largest);
        return value;
    }

    private bool Has(PreviewAccessibility setting)
    {
        return _settings.Accessibility.HasFlag(setting);
    }

    private void Change(PreviewAccessibility setting, bool isOn)
    {
        Change(settings => settings with { Accessibility = isOn ? settings.Accessibility | setting : settings.Accessibility & ~setting });
    }

    private void Change(Func<PreviewSettings, PreviewSettings> change)
    {
        PreviewSettings settings;
        lock (_lock)
        {
            settings = change(_settings);
            _settings = settings;
        }

        // Outside the lock, as the app's handlers run in it.
        _watch?.OnDeviceChanged(settings);
    }
}
