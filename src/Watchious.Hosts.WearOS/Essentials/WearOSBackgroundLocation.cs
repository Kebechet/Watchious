using Android.App;
using Android.Content;
using Android.Runtime;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// For GeolocationListeningRequest.Background, in an app with WatchiousBackgroundLocation.
internal sealed class WearOSBackgroundLocation(Context context, IPermissions permissions, WatchiousTexts texts)
    : WearOSBackgroundUse(context, permissions, typeof(WatchiousLocationService), "the location")
{
    private readonly Context _context = context;

    public override int NotificationId => WearOSSessionNotifications.LocationId;

    protected override Notification CreateNotification(string? text, string? route)
    {
        return WearOSSessionNotifications.CreateOngoingLocation(_context, texts, text, route);
    }
}

// Declared by Watchious.Sdk.BackgroundLocation.targets under this name.
[Register("com/kebechet/watchious/WatchiousLocationService")]
internal sealed class WatchiousLocationService : WatchiousBackgroundService
{
    protected override WearOSBackgroundUse? Use => WatchiousProcess.BackgroundLocation;
}
