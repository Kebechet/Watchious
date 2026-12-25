namespace Watchious.Essentials;

internal readonly record struct BatteryInfo(double? ChargeLevel, BatteryState State, BatteryPowerSource PowerSource);

internal abstract class Battery : IBattery, IDisposable
{
    private readonly WatchedEvent<BatteryInfo, BatteryInfoChangedEventArgs> _infoChanged;
    private readonly WatchedEvent<EnergySaverStatus, EnergySaverStatusChangedEventArgs> _energySaverStatusChanged;

    protected Battery(WatchEvents events)
    {
        _infoChanged = new(events, this, nameof(BatteryInfoChanged), () => Info,
            info => new BatteryInfoChangedEventArgs(info.ChargeLevel, info.State, info.PowerSource), StartInfo, StopInfo);
        _energySaverStatusChanged = new(events, this, nameof(EnergySaverStatusChanged), () => EnergySaverStatus,
            status => new EnergySaverStatusChangedEventArgs(status), StartEnergySaverStatus, StopEnergySaverStatus);
    }

    public event EventHandler<BatteryInfoChangedEventArgs>? BatteryInfoChanged
    {
        add => _infoChanged.Add(value);
        remove => _infoChanged.Remove(value);
    }

    public event EventHandler<EnergySaverStatusChangedEventArgs>? EnergySaverStatusChanged
    {
        add => _energySaverStatusChanged.Add(value);
        remove => _energySaverStatusChanged.Remove(value);
    }

    public double? ChargeLevel => Info.ChargeLevel;

    public BatteryState State => Info.State;

    public BatteryPowerSource PowerSource => Info.PowerSource;

    public abstract EnergySaverStatus EnergySaverStatus { get; }

    protected abstract BatteryInfo Info { get; }

    public virtual void Dispose()
    {
        _infoChanged.Dispose();
        _energySaverStatusChanged.Dispose();
    }

    protected void CheckInfo()
    {
        _infoChanged.Check();
    }

    protected void CheckEnergySaverStatus()
    {
        _energySaverStatusChanged.Check();
    }

    protected abstract void StartInfo();

    protected abstract void StopInfo();

    protected abstract void StartEnergySaverStatus();

    protected abstract void StopEnergySaverStatus();
}
