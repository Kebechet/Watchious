using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Microsoft.Extensions.Logging;
using Watchious.Hosts.WearOS;

namespace Watchious.Samples.HostEvents;

internal sealed class HostEventsActivityExtension(ILogger<HostEventsActivityExtension> logger) : IWatchiousActivityExtension
{
    public void OnCreate(Activity activity, Bundle? savedInstanceState)
    {
        logger.LogInformation("OnCreate: {Intent}", activity.Intent);
    }

    public void OnNewIntent(Activity activity, Intent intent)
    {
        logger.LogInformation("OnNewIntent: {Intent}", intent);
    }

    public void OnActivityResult(Activity activity, int requestCode, Result resultCode, Intent? data)
    {
        logger.LogInformation("OnActivityResult: {RequestCode}, {ResultCode}", requestCode, resultCode);
    }

    public void OnRequestPermissionsResult(Activity activity, int requestCode, string[] permissions, Permission[] grantResults)
    {
        logger.LogInformation("OnRequestPermissionsResult: {RequestCode}, {Permissions}", requestCode, string.Join(", ", permissions));
    }

    public void OnDestroy(Activity activity)
    {
        logger.LogInformation("OnDestroy");
    }
}
