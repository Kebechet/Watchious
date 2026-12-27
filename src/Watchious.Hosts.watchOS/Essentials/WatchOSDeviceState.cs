using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// The numbers of WatchiousDeviceState in platforms/watchOS/Host/DeviceState.swift.
internal enum WatchOSDeviceState
{
    IsSimulator = 0,
    IsWornOnRightWrist = 1,
    IsCrownOnRightSide = 2,
    LowPowerMode = 3,
    ThermalState = 4,
    HasWaterLock = 5,
    IsWaterLocked = 6,
}

// WatchKit has no notification for the battery, so it is read again and again while somebody waits for a change. watchOS stops the
// timer with the app.
internal sealed class WatchOSBattery : Battery
{
    private static readonly TimeSpan ReadInterval = TimeSpan.FromSeconds(10);

    private Timer? _timer;

    public WatchOSBattery(WatchEvents events)
        : base(events)
    {
        WatchOSCallbacks.Battery = this;
    }

    public override EnergySaverStatus EnergySaverStatus =>
        WatchOSNative.DeviceState(WatchOSDeviceState.LowPowerMode) != 0 ? EnergySaverStatus.On : EnergySaverStatus.Off;

    protected override BatteryInfo Info => Read();

    public static BatteryInfo Read()
    {
        var level = WatchOSNative.BatteryLevel();
        var state = WatchOSNative.BatteryState() switch
        {
            1 => BatteryState.Charging,
            2 => BatteryState.Discharging,
            3 => BatteryState.Full,
            _ => BatteryState.Unknown,
        };
        // An Apple Watch has no other charger than the wireless one, and is full only while it is on it.
        var source = state switch
        {
            BatteryState.Charging or BatteryState.Full => BatteryPowerSource.Wireless,
            BatteryState.Discharging => BatteryPowerSource.Battery,
            _ => BatteryPowerSource.Unknown,
        };
        return new BatteryInfo(level < 0 ? null : level, state, source);
    }

    public override void Dispose()
    {
        base.Dispose();
        if (WatchOSCallbacks.Battery == this)
        {
            WatchOSCallbacks.Battery = null;
        }
    }

    internal void OnNativeLowPowerMode()
    {
        CheckEnergySaverStatus();
    }

    protected override void StartInfo()
    {
        _timer = new Timer(_ => CheckInfo(), null, ReadInterval, ReadInterval);
    }

    protected override void StopInfo()
    {
        _timer?.Dispose();
        _timer = null;
    }

    protected override void StartEnergySaverStatus()
    {
        WatchOSNative.DeviceStateObserve(WatchOSDeviceState.LowPowerMode, 1);
    }

    protected override void StopEnergySaverStatus()
    {
        WatchOSNative.DeviceStateObserve(WatchOSDeviceState.LowPowerMode, 0);
    }
}

internal sealed class WatchOSThermalStatus : ThermalStatus
{
    public WatchOSThermalStatus(WatchEvents events)
        : base(events)
    {
        WatchOSCallbacks.ThermalStatus = this;
    }

    // ProcessInfo.ThermalState has the same four, in the same order.
    public override ThermalState State => (ThermalState)WatchOSNative.DeviceState(WatchOSDeviceState.ThermalState);

    public override void Dispose()
    {
        base.Dispose();
        if (WatchOSCallbacks.ThermalStatus == this)
        {
            WatchOSCallbacks.ThermalStatus = null;
        }
    }

    internal void OnNativeChanged()
    {
        CheckState();
    }

    protected override void Start()
    {
        WatchOSNative.DeviceStateObserve(WatchOSDeviceState.ThermalState, 1);
    }

    protected override void Stop()
    {
        WatchOSNative.DeviceStateObserve(WatchOSDeviceState.ThermalState, 0);
    }
}

internal sealed class WatchOSWaterLock : IWaterLock
{
    public bool IsSupported => WatchOSNative.DeviceState(WatchOSDeviceState.HasWaterLock) != 0;

    public bool IsEnabled => WatchOSNative.DeviceState(WatchOSDeviceState.IsWaterLocked) != 0;

    public void Enable()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("This Apple Watch has no Water Lock.");
        }

        WatchOSNative.WaterLockEnable();
    }
}

internal sealed class WatchOSHardwareButtons : IHardwareButtons
{
    public event EventHandler<HardwareButtonPressedEventArgs>? ButtonPressed
    {
        add
        {
        }
        remove
        {
        }
    }

    public bool IsSupported => false;

    public IReadOnlyList<HardwareButtonInfo> Buttons => [];
}

internal sealed class WatchOSOffBodySensor : IOffBodySensor
{
    public event EventHandler<OffBodyChangedEventArgs>? ReadingChanged
    {
        add
        {
        }
        remove
        {
        }
    }

    public bool IsSupported => false;

    public bool IsMonitoring => false;

    public void Start()
    {
        throw new FeatureNotSupportedException("An Apple Watch doesn't tell its apps whether it is worn.");
    }

    public void Stop()
    {
    }
}
