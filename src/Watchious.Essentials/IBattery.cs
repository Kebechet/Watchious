namespace Watchious.Essentials;

/// <summary>
/// MAUI Essentials' IBattery. The watch is asked for changes only while an event has a handler. The events are raised on the
/// platform's thread; a page updates itself through InvokeAsync.
/// </summary>
public interface IBattery
{
    /// <summary>
    /// How full the battery is, from 0 to 1, or null when the platform can't tell (as in the watchOS simulator).
    /// </summary>
    double? ChargeLevel { get; }

    /// <summary>Whether the watch is charging.</summary>
    BatteryState State { get; }

    /// <summary>What the watch runs on: its battery, or a kind of charger.</summary>
    BatteryPowerSource PowerSource { get; }

    /// <summary>
    /// Low Power Mode on watchOS, Battery Saver on Wear OS: the user wants the watch to last, so the app should do less.
    /// </summary>
    EnergySaverStatus EnergySaverStatus { get; }

    /// <summary>
    /// The level, the state or the source has changed. watchOS doesn't tell, so there it comes up to ten seconds late.
    /// </summary>
    event EventHandler<BatteryInfoChangedEventArgs>? BatteryInfoChanged;

    /// <summary>The user, or the watch itself, turned the energy saver on or off.</summary>
    event EventHandler<EnergySaverStatusChangedEventArgs>? EnergySaverStatusChanged;
}

/// <summary>Whether the watch is charging.</summary>
public enum BatteryState
{
    /// <summary>The watch doesn't tell.</summary>
    Unknown,

    /// <summary>The battery is being charged.</summary>
    Charging,

    /// <summary>The watch runs on its battery.</summary>
    Discharging,

    /// <summary>The watch is on its charger, and the battery is full.</summary>
    Full,

    /// <summary>
    /// On the charger without charging, for example because the watch is too warm or spares its battery. Wear OS only.
    /// </summary>
    NotCharging,
}

/// <summary>What the watch runs on.</summary>
public enum BatteryPowerSource
{
    /// <summary>The watch doesn't tell.</summary>
    Unknown,

    /// <summary>The watch's own battery.</summary>
    Battery,

    /// <summary>A charger in a socket, also one with contacts.</summary>
    AC,

    /// <summary>A computer or charger with USB.</summary>
    Usb,

    /// <summary>A wireless charger. Always the one of an Apple Watch on its charger.</summary>
    Wireless,
}

/// <summary>Whether the watch saves energy.</summary>
public enum EnergySaverStatus
{
    /// <summary>The watch doesn't tell.</summary>
    Unknown,

    /// <summary>The watch saves energy, so the app should do less.</summary>
    On,

    /// <summary>The watch works as usual.</summary>
    Off,
}

/// <summary>What IBattery.BatteryInfoChanged tells.</summary>
/// <param name="chargeLevel">From 0 to 1, or null when the platform can't tell.</param>
/// <param name="state">Whether the watch is charging.</param>
/// <param name="powerSource">What the watch runs on.</param>
public sealed class BatteryInfoChangedEventArgs(double? chargeLevel, BatteryState state, BatteryPowerSource powerSource) : EventArgs
{
    /// <summary>From 0 to 1, or null when the platform can't tell.</summary>
    public double? ChargeLevel { get; } = chargeLevel;

    /// <summary>Whether the watch is charging.</summary>
    public BatteryState State { get; } = state;

    /// <summary>What the watch runs on.</summary>
    public BatteryPowerSource PowerSource { get; } = powerSource;
}

/// <summary>What IBattery.EnergySaverStatusChanged tells.</summary>
/// <param name="energySaverStatus">The new status.</param>
public sealed class EnergySaverStatusChangedEventArgs(EnergySaverStatus energySaverStatus) : EventArgs
{
    /// <summary>The new status.</summary>
    public EnergySaverStatus EnergySaverStatus { get; } = energySaverStatus;
}
