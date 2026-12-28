using Watchious.Essentials;
using Watchious.Preview;

namespace Watchious.Testing;

/// <summary>What the watch APIs tell the app about the watch and its user.</summary>
/// <remarks>
/// A change raises the app's events, as on a watch. A page that draws itself in answer to one may do so a moment later:
/// WatchScreen.WaitForAsync.
/// </remarks>
public sealed class TestDevice
{
    private readonly Lock _lock = new();
    private PreviewSettings _settings = PreviewSettings.Default;
    private TestWatch? _watch;

    /// <summary>Whether the app is in use (IAppLifecycle).</summary>
    public AppState AppState
    {
        get => _settings.AppState;
        set => Change(settings => settings with { AppState = value });
    }

    /// <summary>Whether the screen is dimmed (IAmbientMode).</summary>
    public bool IsAmbient
    {
        get => _settings.IsAmbient;
        set => Change(settings => settings with { IsAmbient = value });
    }

    /// <summary>What the user answers when the app asks for a permission. An answer stays, as on a watch.</summary>
    public PermissionStatus PermissionAnswer
    {
        get => _settings.PermissionAnswer;
        set => Change(settings => settings with { PermissionAnswer = value });
    }

    /// <summary>How full the battery is: IBattery's ChargeLevel, but from 0 to 100.</summary>
    public int BatteryPercent
    {
        get => _settings.BatteryPercent;
        set => Change(settings => settings with { BatteryPercent = Within(value, 100) });
    }

    /// <summary>Whether the watch is on its charger (IBattery).</summary>
    public bool IsCharging
    {
        get => _settings.IsCharging;
        set => Change(settings => settings with { IsCharging = value });
    }

    /// <summary>Whether the watch saves energy (IBattery's EnergySaverStatus).</summary>
    public bool IsPowerSaving
    {
        get => _settings.IsPowerSaving;
        set => Change(settings => settings with { IsPowerSaving = value });
    }

    /// <summary>How warm the watch is (IThermalStatus).</summary>
    public ThermalState ThermalState
    {
        get => _settings.ThermalState;
        set => Change(settings => settings with { ThermalState = value });
    }

    /// <summary>Whether the watch has a network connection (IConnectivity). On Wear OS: an Apple Watch doesn't tell.</summary>
    public bool IsOnline
    {
        get => _settings.IsOnline;
        set => Change(settings => settings with { IsOnline = value });
    }

    /// <summary>Whether the user wears the watch (IOffBodySensor), on Wear OS.</summary>
    public bool IsWorn
    {
        get => _settings.IsWorn;
        set => Change(settings => settings with { IsWorn = value });
    }

    /// <summary>How many extra buttons the watch has (IHardwareButtons), on Wear OS: 0 to 3.</summary>
    public int HardwareButtonCount
    {
        get => _settings.HardwareButtonCount;
        set => Change(settings => settings with { HardwareButtonCount = Within(value, 3) });
    }

    /// <summary>
    /// How fast the user moves along the GpxRoute, in kilometres per hour, up to 40. The positions, the steps, the sensors and
    /// a workout tell of the same walk, run or ride.
    /// </summary>
    public int Speed
    {
        get => _settings.Speed;
        set => Change(settings => settings with { Speed = Within(value, 40) });
    }

    /// <summary>
    /// The heart rate of a workout and of IHealthService.HeartRate, in beats per minute. 0 for one that fits the Speed.
    /// </summary>
    public int HeartRate
    {
        get => _settings.HeartRate;
        set => Change(settings => settings with { HeartRate = Within(value, 220) });
    }

    /// <summary>
    /// The user's way: the name of a GPX file in the app project's Simulation folder, without ".gpx". Empty for the first one
    /// there, or else a built-in round of 1 km.
    /// </summary>
    public string GpxRoute
    {
        get => _settings.Route;
        set => Change(settings => settings with { Route = value });
    }

    /// <summary>Whether IGeolocation finds the watch, unlike indoors.</summary>
    public bool IsPositionFound
    {
        get => _settings.IsPositionFound;
        set => Change(settings => settings with { IsPositionFound = value });
    }

    /// <summary>Whether a made-up heart rate strap is near the watch, which sends HeartRate (IBluetooth). It is, unless a test says otherwise.</summary>
    public bool IsHeartRateStrapNear
    {
        get => _settings.IsHeartRateStrapNear;
        set => Change(settings => settings with { IsHeartRateStrapNear = value });
    }

    /// <summary>Whether the phone can be reached (IPhoneMessaging.IsPhoneReachableAsync).</summary>
    public bool IsPhoneInReach
    {
        get => _settings.IsPhoneInReach;
        set => Change(settings => settings with { IsPhoneInReach = value });
    }

    /// <summary>Whether the phone app is installed (IPhoneMessaging.IsCompanionAppInstalledAsync).</summary>
    public bool IsPhoneAppInstalled
    {
        get => _settings.IsPhoneAppInstalled;
        set => Change(settings => settings with { IsPhoneAppInstalled = value });
    }

    /// <summary>Whether the user wants less motion (IAccessibilitySettings).</summary>
    public bool IsReduceMotionEnabled
    {
        get => Has(PreviewAccessibility.ReduceMotion);
        set => Change(PreviewAccessibility.ReduceMotion, value);
    }

    /// <summary>Whether the user wants fewer see-through parts (IAccessibilitySettings).</summary>
    public bool IsReduceTransparencyEnabled
    {
        get => Has(PreviewAccessibility.ReduceTransparency);
        set => Change(PreviewAccessibility.ReduceTransparency, value);
    }

    /// <summary>Whether the user wants more contrast (IAccessibilitySettings).</summary>
    public bool IsHighContrastEnabled
    {
        get => Has(PreviewAccessibility.HighContrast);
        set => Change(PreviewAccessibility.HighContrast, value);
    }

    /// <summary>Whether VoiceOver or TalkBack is running (IAccessibilitySettings).</summary>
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
