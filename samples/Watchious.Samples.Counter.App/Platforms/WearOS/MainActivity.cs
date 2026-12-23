using Android.App;
using Android.Content.PM;
using Watchious.Hosts.WearOS;

namespace Watchious.Samples.Counter.App;

// Compose redraws itself on these changes; without them Android would restart the activity, and with it every page.
[Activity(
    Name = "com.kebechet.watchious.samples.counter.MainActivity",
    Label = "Watchious Counter",
    MainLauncher = true,
    Exported = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.Density | ConfigChanges.FontScale | ConfigChanges.Keyboard
        | ConfigChanges.KeyboardHidden | ConfigChanges.LayoutDirection | ConfigChanges.Locale | ConfigChanges.Navigation
        | ConfigChanges.Orientation | ConfigChanges.ScreenLayout | ConfigChanges.ScreenSize
        | ConfigChanges.SmallestScreenSize | ConfigChanges.UiMode)]
public class MainActivity : WatchiousActivity
{
}
