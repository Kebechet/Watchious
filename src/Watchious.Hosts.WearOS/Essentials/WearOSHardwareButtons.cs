using Android.Content;
using Android.Views;
using AndroidX.Wear.Input;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSHardwareButtons(Context context, WatchEvents events) : IHardwareButtons
{
    private static readonly Dictionary<Keycode, HardwareButton> Keys = new()
    {
        [Keycode.Stem1] = HardwareButton.Stem1,
        [Keycode.Stem2] = HardwareButton.Stem2,
        [Keycode.Stem3] = HardwareButton.Stem3,
    };

    private readonly HashSet<HardwareButton> _handled = [];

    public event EventHandler<HardwareButtonPressedEventArgs>? ButtonPressed;

    public bool IsSupported => Buttons.Count > 0;

    // Read each time: they change their places when the user turns the watch around for the other wrist.
    public IReadOnlyList<HardwareButtonInfo> Buttons => ReadButtons();

    // From the activity, on the main thread. Whether the app has used the press, which also covers the button's way up and the
    // repetitions while it is held.
    public bool OnKey(KeyEvent key)
    {
        if (!Keys.TryGetValue(key.KeyCode, out var button))
        {
            return false;
        }

        if (key.Action == KeyEventActions.Down && key.RepeatCount == 0)
        {
            var args = new HardwareButtonPressedEventArgs(button);
            events.Raise(ButtonPressed, this, args);
            if (args.IsHandled)
            {
                _handled.Add(button);
            }
            else
            {
                _handled.Remove(button);
            }
        }

        return _handled.Contains(button);
    }

    private List<HardwareButtonInfo> ReadButtons()
    {
        var density = context.Resources!.DisplayMetrics!.Density;
        var buttons = new List<HardwareButtonInfo>();
        foreach (var (key, button) in Keys)
        {
            // Null for a button that the watch doesn't have.
            var info = WearableButtons.GetButtonInfo(context, (int)key);
            if (info is null)
            {
                continue;
            }

            // GetButtonLabel throws for a button that the watch doesn't say the place of.
            buttons.Add(info.LocationZone == WearableButtons.LocationUnknown
                ? new HardwareButtonInfo(button, null, null, null)
                : new HardwareButtonInfo(button, WearableButtons.GetButtonLabel(context, (int)key), info.GetX() / density, info.GetY() / density));
        }

        return buttons;
    }
}
