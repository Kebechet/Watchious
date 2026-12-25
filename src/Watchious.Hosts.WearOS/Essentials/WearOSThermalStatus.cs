using Android.Content;
using Android.OS;
using Watchious.Essentials;
using Action = System.Action;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSThermalStatus : Watchious.Essentials.ThermalStatus
{
    private readonly PowerManager? _power;
    private readonly Listener _listener;

    public WearOSThermalStatus(Context context, WatchEvents events)
        : base(events)
    {
        _power = context.GetSystemService(Context.PowerService) as PowerManager;
        _listener = new Listener(CheckState);
    }

    public override ThermalState State => WearOSPower.ToThermalState((int)(_power?.CurrentThermalStatus ?? 0));

    protected override void Start()
    {
        _power?.AddThermalStatusListener(_listener);
    }

    protected override void Stop()
    {
        _power?.RemoveThermalStatusListener(_listener);
    }

    private sealed class Listener(Action changed) : Java.Lang.Object, PowerManager.IOnThermalStatusChangedListener
    {
        public void OnThermalStatusChanged([global::Android.Runtime.GeneratedEnum] Android.OS.ThermalStatus status)
        {
            changed();
        }
    }
}
