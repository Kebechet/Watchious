using Watchious.Essentials;

namespace Watchious.Preview;

// The stand-ins that tell what the page's controls say about the watch (PreviewSettings).
internal sealed class PreviewBattery : Battery
{
    private readonly PreviewWatch _watch;

    public PreviewBattery(PreviewWatch watch, WatchEvents events)
        : base(events)
    {
        _watch = watch;
        watch.SettingsChanged += OnSettingsChanged;
    }

    public override EnergySaverStatus EnergySaverStatus => _watch.Settings.IsPowerSaving ? EnergySaverStatus.On : EnergySaverStatus.Off;

    protected override BatteryInfo Info
    {
        get
        {
            var settings = _watch.Settings;
            return new BatteryInfo(
                settings.BatteryPercent / 100.0,
                !settings.IsCharging ? BatteryState.Discharging : settings.BatteryPercent == 100 ? BatteryState.Full : BatteryState.Charging,
                settings.IsCharging ? BatteryPowerSource.Wireless : BatteryPowerSource.Battery);
        }
    }

    public override void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
        base.Dispose();
    }

    protected override void StartInfo()
    {
    }

    protected override void StopInfo()
    {
    }

    protected override void StartEnergySaverStatus()
    {
    }

    protected override void StopEnergySaverStatus()
    {
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        CheckInfo();
        CheckEnergySaverStatus();
    }
}

internal sealed class PreviewThermalStatus : ThermalStatus
{
    private readonly PreviewWatch _watch;

    public PreviewThermalStatus(PreviewWatch watch, WatchEvents events)
        : base(events)
    {
        _watch = watch;
        watch.SettingsChanged += OnSettingsChanged;
    }

    public override ThermalState State => _watch.Settings.ThermalState;

    public override void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
        base.Dispose();
    }

    protected override void Start()
    {
    }

    protected override void Stop()
    {
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        CheckState();
    }
}

internal sealed class PreviewConnectivity(PreviewWatch watch) : IConnectivity
{
    // An Apple Watch doesn't tell.
    public NetworkAccess NetworkAccess => watch.Settings.IsOnline || watch.Platform == PreviewPlatform.watchOS ? NetworkAccess.Internet : NetworkAccess.None;
}

internal sealed class PreviewAppLifecycle : IAppLifecycle, IDisposable
{
    private readonly PreviewWatch _watch;
    private readonly WatchEvents _events;

    public PreviewAppLifecycle(PreviewWatch watch, WatchEvents events)
    {
        _watch = watch;
        _events = events;
        watch.SettingsChanged += OnSettingsChanged;
    }

    public event EventHandler<AppStateChangedEventArgs>? StateChanged;

    public AppState State => FindState(_watch.Settings);

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
    }

    // The lowered wrist dims the screen, and only an Apple Watch's app is no longer in use then.
    private AppState FindState(PreviewSettings settings)
    {
        return settings.AppState == AppState.Active && settings.IsAmbient && _watch.Platform == PreviewPlatform.watchOS
            ? AppState.Inactive
            : settings.AppState;
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        var state = State;
        if (state != FindState(previous))
        {
            _events.Raise(StateChanged, this, new AppStateChangedEventArgs(state));
        }
    }
}

internal sealed class PreviewOffBodySensor : IOffBodySensor, IDisposable
{
    private readonly PreviewWatch _watch;
    private readonly WatchEvents _events;

    public PreviewOffBodySensor(PreviewWatch watch, WatchEvents events)
    {
        _watch = watch;
        _events = events;
        watch.SettingsChanged += OnSettingsChanged;
    }

    public event EventHandler<OffBodyChangedEventArgs>? ReadingChanged;

    public bool IsSupported => _watch.Platform == PreviewPlatform.WearOS;

    public bool IsMonitoring { get; private set; }

    public void Start()
    {
        if (!IsSupported)
        {
            throw new FeatureNotSupportedException("An Apple Watch doesn't tell its apps whether it is worn.");
        }

        if (IsMonitoring)
        {
            throw new InvalidOperationException("The off-body sensor is already monitoring; call Stop first.");
        }

        IsMonitoring = true;
        // As on a watch, where the first reading comes after Start has returned.
        _ = Task.Run(Report);
    }

    public void Stop()
    {
        IsMonitoring = false;
    }

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
        IsMonitoring = false;
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        if (previous.IsWorn != _watch.Settings.IsWorn)
        {
            Report();
        }
    }

    private void Report()
    {
        if (IsMonitoring)
        {
            _events.Raise(ReadingChanged, this, new OffBodyChangedEventArgs(new OffBodyData(_watch.Settings.IsWorn)));
        }
    }
}
