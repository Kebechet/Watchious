using Foundation;
using WatchConnectivity;

namespace Watchious.Samples.Phone.Platforms.iOS;

// A user info for what the watch app shows on the watch face: iOS brings it to the watch at once, up to 50 times a day.
// Plugin.Maui.WearableMessaging (0.6.5) doesn't have it. This is the plugin's session, and the watch app gets both the same way.
// https://developer.apple.com/documentation/watchconnectivity/wcsession/transfercurrentcomplicationuserinfo(_:)
public static class WatchFaceTransfer
{
    // False without a complication of the app on the watch face, and once the day's transfers are used up. Then it goes as any other.
    public static bool TrySend(string key, string value)
    {
        var session = WCSession.DefaultSession;
        if (session.ActivationState != WCSessionActivationState.Activated || session.RemainingComplicationUserInfoTransfers == 0)
        {
            return false;
        }

        session.TransferCurrentComplicationUserInfo(new NSDictionary<NSString, NSObject>(new NSString(key), new NSString(value)));
        return true;
    }
}
