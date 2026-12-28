using Android.Bluetooth;
using Android.Content;

namespace Watchious.Bluetooth.WearOS;

// Tells when the user turns Bluetooth off and on. Android ends every search and connection then, and doesn't tell them.
internal sealed class BluetoothPower(Context context, Action<bool> changed) : BroadcastReceiver
{
    public void Watch()
    {
        context.RegisterReceiver(this, new IntentFilter(BluetoothAdapter.ActionStateChanged));
    }

    public void Unwatch()
    {
        context.UnregisterReceiver(this);
    }

    public override void OnReceive(Context? _, Intent? intent)
    {
        var state = (State)(intent?.GetIntExtra(BluetoothAdapter.ExtraState, 0) ?? 0);
        if (state is State.On or State.Off)
        {
            changed(state == State.On);
        }
    }
}
