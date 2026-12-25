namespace Watchious.Essentials;

// MAUI Essentials' IBattery. The watch is asked for changes only while an event has a handler. The events are raised on the
// platform's thread; a page updates itself through InvokeAsync.
public interface IBattery
{
    // From 0 to 1, or null when the platform can't tell (as in the watchOS simulator).
    double? ChargeLevel { get; }

    BatteryState State { get; }

    BatteryPowerSource PowerSource { get; }

    // Low Power Mode on watchOS, Battery Saver on Wear OS: the user wants the watch to last, so the app should do less.
    EnergySaverStatus EnergySaverStatus { get; }

    // The level, the state or the source has changed. watchOS doesn't tell, so there it comes up to ten seconds late.
    event EventHandler<BatteryInfoChangedEventArgs>? BatteryInfoChanged;

    event EventHandler<EnergySaverStatusChangedEventArgs>? EnergySaverStatusChanged;
}

public enum BatteryState
{
    Unknown,
    Charging,
    Discharging,
    Full,

    // On the charger without charging, for example because the watch is too warm or spares its battery. Wear OS only.
    NotCharging,
}

public enum BatteryPowerSource
{
    Unknown,
    Battery,

    // Also a charger with contacts.
    AC,
    Usb,

    // Always the one of an Apple Watch on its charger.
    Wireless,
}

public enum EnergySaverStatus
{
    Unknown,
    On,
    Off,
}

public sealed class BatteryInfoChangedEventArgs(double? chargeLevel, BatteryState state, BatteryPowerSource powerSource) : EventArgs
{
    public double? ChargeLevel { get; } = chargeLevel;

    public BatteryState State { get; } = state;

    public BatteryPowerSource PowerSource { get; } = powerSource;
}

public sealed class EnergySaverStatusChangedEventArgs(EnergySaverStatus energySaverStatus) : EventArgs
{
    public EnergySaverStatus EnergySaverStatus { get; } = energySaverStatus;
}
