using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace Watchious.Hosts.WearOS;

// The callbacks that Android gives only to the app's activity, for optional packages. Register it as a singleton
// (services.AddSingleton<IWatchiousActivityExtension, ...>). WatchiousActivity calls each one, on the main thread. An
// exception goes to the app's error handlers, and the others are still called.
// The extension lives as long as the process and an activity doesn't, so one that keeps the activity lets it go in OnDestroy.
// What has to run when the process starts, also without an activity, is an IHostedService (services.AddHostedService).
public interface IWatchiousActivityExtension
{
    // activity.Intent is what opened it. With a savedInstanceState, Android created the activity again, and an earlier one
    // already had the intent.
    void OnCreate(Activity activity, Bundle? savedInstanceState)
    {
    }

    // An intent for the activity that is already open, which gets it instead of a second activity when its LaunchMode is
    // SingleTop, as in the template.
    void OnNewIntent(Activity activity, Intent intent)
    {
    }

    // Here and in OnRequestPermissionsResult, the answers to requests that Watchious's own services made aren't included.
    void OnActivityResult(Activity activity, int requestCode, Result resultCode, Intent? data)
    {
    }

    void OnRequestPermissionsResult(Activity activity, int requestCode, string[] permissions, Permission[] grantResults)
    {
    }

    void OnDestroy(Activity activity)
    {
    }
}
