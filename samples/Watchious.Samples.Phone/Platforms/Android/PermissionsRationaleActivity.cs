using Android.App;
using Android.OS;

namespace Watchious.Samples.Phone.Platforms.Android;

// Health Connect shows its permission dialog only for an app that has this page, where an app shows its privacy policy:
// https://developer.android.com/health-and-fitness/guides/health-connect/develop/get-started#show-privacy-policy
[Activity(Name = "com.kebechet.watchious.phone.PermissionsRationaleActivity", Exported = true)]
[IntentFilter(["androidx.health.ACTION_SHOW_PERMISSIONS_RATIONALE"])]
public sealed class PermissionsRationaleActivity : Activity
{
    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        Finish();
    }
}
