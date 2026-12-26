using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;

namespace Watchious.Hosts.WearOS;

/// <summary>The callbacks that Android gives only to the app's activity, for optional packages.</summary>
/// <remarks>
/// Register it as a singleton (services.AddSingleton&lt;IWatchiousActivityExtension, ...&gt;). WatchiousActivity calls each
/// one, on the main thread. An exception goes to the app's error handlers, and the others are still called. The extension lives
/// as long as the process and an activity doesn't, so one that keeps the activity lets it go in OnDestroy. What has to run when
/// the process starts, also without an activity, is an IHostedService (services.AddHostedService).
/// </remarks>
public interface IWatchiousActivityExtension
{
    /// <summary>The activity was created.</summary>
    /// <remarks>
    /// activity.Intent is what opened it. With a savedInstanceState, Android created the activity again, and an earlier one
    /// already had the intent.
    /// </remarks>
    /// <param name="activity">The app's activity.</param>
    /// <param name="savedInstanceState">What an earlier activity kept, or null.</param>
    void OnCreate(Activity activity, Bundle? savedInstanceState)
    {
    }

    /// <summary>
    /// An intent for the activity that is already open, which gets it instead of a second activity when its LaunchMode is
    /// SingleTop, as in the template.
    /// </summary>
    /// <param name="activity">The app's activity.</param>
    /// <param name="intent">The new intent.</param>
    void OnNewIntent(Activity activity, Intent intent)
    {
    }

    /// <summary>The result of an activity that this extension started.</summary>
    /// <remarks>
    /// Here and in OnRequestPermissionsResult, the answers to requests that Watchious's own services made aren't included.
    /// </remarks>
    /// <param name="activity">The app's activity.</param>
    /// <param name="requestCode">The number of the request.</param>
    /// <param name="resultCode">Whether it went well.</param>
    /// <param name="data">The result.</param>
    void OnActivityResult(Activity activity, int requestCode, Result resultCode, Intent? data)
    {
    }

    /// <summary>What the user answered to a permission question of this extension.</summary>
    /// <param name="activity">The app's activity.</param>
    /// <param name="requestCode">The number of the request.</param>
    /// <param name="permissions">Android's names of the permissions.</param>
    /// <param name="grantResults">The answer for each.</param>
    void OnRequestPermissionsResult(Activity activity, int requestCode, string[] permissions, Permission[] grantResults)
    {
    }

    /// <summary>The activity goes away.</summary>
    /// <param name="activity">The app's activity.</param>
    void OnDestroy(Activity activity)
    {
    }
}
