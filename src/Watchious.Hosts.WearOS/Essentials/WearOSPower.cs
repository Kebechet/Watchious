using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// What Android's numbers of BatteryManager and PowerManager mean. Without Android's types, so that the unit tests can use it.
internal static class WearOSPower
{
    private const int StatusCharging = 2;
    private const int StatusDischarging = 3;
    private const int StatusNotCharging = 4;
    private const int StatusFull = 5;

    private const int NotPlugged = 0;
    private const int PluggedAC = 1;
    private const int PluggedUsb = 2;
    private const int PluggedWireless = 4;
    private const int PluggedDock = 8;

    private const int ThermalNone = 0;
    private const int ThermalModerate = 2;
    private const int ThermalSevere = 3;

    public static BatteryState ToState(int status, int plugged)
    {
        return status switch
        {
            StatusCharging => BatteryState.Charging,
            StatusDischarging => BatteryState.Discharging,
            // Some watches say this also when they are off the charger.
            StatusNotCharging => plugged == NotPlugged ? BatteryState.Discharging : BatteryState.NotCharging,
            StatusFull => BatteryState.Full,
            _ => BatteryState.Unknown,
        };
    }

    public static BatteryPowerSource ToPowerSource(int plugged)
    {
        return plugged switch
        {
            NotPlugged => BatteryPowerSource.Battery,
            PluggedAC or PluggedDock => BatteryPowerSource.AC,
            PluggedUsb => BatteryPowerSource.Usb,
            PluggedWireless => BatteryPowerSource.Wireless,
            _ => BatteryPowerSource.Unknown,
        };
    }

    // Moderate still counts as Fair: "throttling where UX is not largely impacted".
    public static ThermalState ToThermalState(int status)
    {
        return status switch
        {
            <= ThermalNone => ThermalState.Nominal,
            <= ThermalModerate => ThermalState.Fair,
            ThermalSevere => ThermalState.Serious,
            _ => ThermalState.Critical,
        };
    }
}
