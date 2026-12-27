using Android.App;
using Android.Content;
using Android.OS;
using Android.Views;
using AndroidX.Wear.Input;
using Watchious.Essentials;
using Xunit;

namespace Watchious.DeviceTests;

// No emulator has an extra button, so the watch's library is told of some, but each one presses them for adb.
public class HardwareButtonsTests(IHardwareButtons hardwareButtons)
{
    public void ButtonsAreWhereTheWatchSays()
    {
        // Arrange
        // Throws in an app whose manifest doesn't name the watch's library.
        var hasButtons = hardwareButtons.IsSupported;
        var metrics = Application.Context.Resources!.DisplayMetrics!;
        WearableButtons.SetWearableButtonsProvider(new FakeButtons(new()
        {
            [(int)Keycode.Stem1] = (metrics.WidthPixels, 0),
            [(int)Keycode.Stem3] = (float.MaxValue, float.MaxValue),
        }));

        // Act
        var buttons = hardwareButtons.Buttons;

        // Assert
        Assert.False(hasButtons);
        Assert.Equal([HardwareButton.Stem1, HardwareButton.Stem3], buttons.Select(info => info.Button));
        Assert.Equal(metrics.WidthPixels / metrics.Density, buttons[0].X!.Value, 0.01);
        Assert.Equal(0, buttons[0].Y);
        Assert.False(string.IsNullOrEmpty(buttons[0].Label));
        Assert.Equal(new HardwareButtonInfo(HardwareButton.Stem3, null, null, null), buttons[1]);
    }

    public async Task PressComesOnceOnTheMainThread()
    {
        // Arrange
        var pressed = new List<string>();
        hardwareButtons.ButtonPressed += OnButtonPressed;

        // Act
        try
        {
            Watch.PressExtraButton(2);
            Watch.PressExtraButton(1);
            await Eventually.IsTrueAsync(() => pressed.Count > 1);
        }
        finally
        {
            hardwareButtons.ButtonPressed -= OnButtonPressed;
        }

        // Assert
        Assert.Equal(["Stem2 True", "Stem1 True"], pressed);

        void OnButtonPressed(object? sender, HardwareButtonPressedEventArgs e)
        {
            e.IsHandled = true;
            pressed.Add($"{e.Button} {Looper.MainLooper!.IsCurrentThread}");
        }
    }

    private sealed class FakeButtons(Dictionary<int, (float X, float Y)> places) : Java.Lang.Object, IWearableButtonsProvider
    {
        public int[] GetAvailableButtonKeyCodes(Context? context)
        {
            return [.. places.Keys];
        }

        // As WearableInputDevice of the watch's library com.google.android.wearable.
        public Bundle GetButtonInfo(Context? context, int keycode)
        {
            var info = new Bundle();
            if (places.TryGetValue(keycode, out var place))
            {
                info.PutFloat("x_key", place.X);
                info.PutFloat("y_key", place.Y);
            }

            return info;
        }
    }
}
