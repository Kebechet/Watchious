using Android.Content;
using Android.OS;
using Watchious.Essentials;
using Action = System.Action;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSBattery : Battery
{
    private readonly Context _context;
    private readonly PowerManager? _power;
    private readonly Receiver _infoReceiver;
    private readonly Receiver _energySaverReceiver;

    public WearOSBattery(Context context, WatchEvents events)
        : base(events)
    {
        _context = context;
        _power = context.GetSystemService(Context.PowerService) as PowerManager;
        _infoReceiver = new Receiver(CheckInfo);
        _energySaverReceiver = new Receiver(CheckEnergySaverStatus);
    }

    public override EnergySaverStatus EnergySaverStatus => _power is null
        ? EnergySaverStatus.Unknown
        : _power.IsPowerSaveMode ? EnergySaverStatus.On : EnergySaverStatus.Off;

    protected override BatteryInfo Info
    {
        get
        {
            // The battery broadcast is sticky: registering without a receiver just returns the latest one.
            using var filter = new IntentFilter(Intent.ActionBatteryChanged);
            using var status = _context.RegisterReceiver(null, filter);
            var level = status?.GetIntExtra(BatteryManager.ExtraLevel, -1) ?? -1;
            var scale = status?.GetIntExtra(BatteryManager.ExtraScale, -1) ?? -1;
            var plugged = status?.GetIntExtra(BatteryManager.ExtraPlugged, -1) ?? -1;
            return new BatteryInfo(
                level < 0 || scale <= 0 ? null : (double)level / scale,
                WearOSPower.ToState(status?.GetIntExtra(BatteryManager.ExtraStatus, -1) ?? -1, plugged),
                WearOSPower.ToPowerSource(plugged));
        }
    }

    protected override void StartInfo()
    {
        Register(_infoReceiver, Intent.ActionBatteryChanged);
    }

    protected override void StopInfo()
    {
        _context.UnregisterReceiver(_infoReceiver);
    }

    protected override void StartEnergySaverStatus()
    {
        Register(_energySaverReceiver, PowerManager.ActionPowerSaveModeChanged);
    }

    protected override void StopEnergySaverStatus()
    {
        _context.UnregisterReceiver(_energySaverReceiver);
    }

    private void Register(Receiver receiver, string action)
    {
        using var filter = new IntentFilter(action);
        _context.RegisterReceiver(receiver, filter);
    }

    private sealed class Receiver(Action received) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            received();
        }
    }
}
