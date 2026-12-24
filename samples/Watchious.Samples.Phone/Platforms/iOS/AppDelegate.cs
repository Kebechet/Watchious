using Foundation;
using UIKit;
using Watchious.Samples.Phone.Platforms.iOS;

namespace Watchious.Samples.Phone;

[Register("AppDelegate")]
public class AppDelegate : MauiUIApplicationDelegate
{
    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        MirroredWorkout.Shared.Listen();
        return base.FinishedLaunching(application, launchOptions);
    }

    protected override MauiApp CreateMauiApp()
    {
        return MauiProgram.CreateMauiApp();
    }
}
