using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Speech;
using Watchious.Hosts.WearOS;

namespace Watchious.DeviceTests;

// Compose redraws itself on these changes; without them Android would restart the activity, and with it every page.
[Activity(
    Name = "com.kebechet.watchious.devicetests.MainActivity",
    Label = "Watchious tests",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Density | ConfigChanges.FontScale | ConfigChanges.Keyboard
        | ConfigChanges.KeyboardHidden | ConfigChanges.LayoutDirection | ConfigChanges.Locale | ConfigChanges.Navigation
        | ConfigChanges.Orientation | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize
        | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode)]
public class MainActivity : WatchiousActivity
{
    public override void StartActivityForResult(Intent? intent, int requestCode, Bundle? options)
    {
        if (intent?.Action == RecognizerIntent.ActionRecognizeSpeech)
        {
            FakeVoiceInput.Replace(intent);
        }

        base.StartActivityForResult(intent, requestCode, options);
    }
}
