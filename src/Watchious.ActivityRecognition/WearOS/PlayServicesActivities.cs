using Android.App;
using Android.Content;
using Android.Gms.Common;
using Android.Gms.Extensions;
using Android.Gms.Location;
using AndroidX.Core.Content;
using Microsoft.Extensions.Logging;
using GoogleActivityRecognition = Android.Gms.Location.ActivityRecognition;

namespace Watchious.ActivityRecognition.WearOS;

// Google Play services sends each activity as a broadcast, which only this app gets.
internal sealed class PlayServicesActivities(ILogger logger) : IActivityBackend
{
    private const string Action = "com.kebechet.watchious.ACTIVITY_RECOGNIZED";
    // How often Google Play services looks at the sensors, in milliseconds. A longer time saves battery, but tells a new activity later.
    private const long Interval = 5_000;

    private readonly Context _context = Application.Context;
    private Receiver? _receiver;

    public bool IsSupported => GoogleApiAvailability.Instance.IsGooglePlayServicesAvailable(_context) == ConnectionResult.Success;

    public async Task StartAsync(Action<RecognizedActivity> received)
    {
        _receiver = new Receiver(received);
        ContextCompat.RegisterReceiver(_context, _receiver, new IntentFilter(Action), ContextCompat.ReceiverNotExported);
        await GoogleActivityRecognition.GetClient(_context).RequestActivityUpdates(Interval, CreateIntent()).AsAsync();
    }

    public void Stop()
    {
        _context.UnregisterReceiver(_receiver);
        _receiver = null;
        _ = RemoveUpdatesAsync();
    }

    private async Task RemoveUpdatesAsync()
    {
        try
        {
            await GoogleActivityRecognition.GetClient(_context).RemoveActivityUpdates(CreateIntent()).AsAsync();
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Google Play services didn't stop looking for the user's activity.");
        }
    }

    // Mutable, as Google Play services puts the activities into it, which every such intent is before Android 12. Android sends one
    // only to a named app.
    private PendingIntent CreateIntent()
    {
        var intent = new Intent(Action).SetPackage(_context.PackageName);
        var mutable = OperatingSystem.IsAndroidVersionAtLeast(31) ? PendingIntentFlags.Mutable : 0;
        return PendingIntent.GetBroadcast(_context, 0, intent, mutable | PendingIntentFlags.UpdateCurrent)!;
    }

    private sealed class Receiver(Action<RecognizedActivity> received) : BroadcastReceiver
    {
        public override void OnReceive(Context? context, Intent? intent)
        {
            var result = intent is null ? null : ActivityRecognitionResult.ExtractResult(intent);
            if (result is null)
            {
                return;
            }

            var activity = PlatformActivities.FromGoogle(
                [.. result.ProbableActivities.Select(activity => (activity.Type, activity.Confidence))],
                DateTimeOffset.FromUnixTimeMilliseconds(result.Time));
            if (activity is not null)
            {
                received(activity);
            }
        }
    }
}
