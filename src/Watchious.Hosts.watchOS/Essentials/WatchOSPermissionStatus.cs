using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// Apple's own numbers for the state of a permission (platforms/watchOS/Host/Permissions.swift), as MAUI's statuses.
internal static class WatchOSPermissionStatus
{
    // The app's Info.plist has no text for the question, so the host was built without the code that asks.
    public const int NotDeclared = -1;

    // Added to CLAuthorizationStatus.
    public const int LocationIsTurnedOff = 0x100;
    public const int LocationIsApproximate = 0x200;
    public const int WasAskedForAlways = 0x400;

    // CLAuthorizationStatus: 0 not asked, 1 restricted, 2 denied, 3 always, 4 while the user uses the app.
    public static PermissionStatus OfLocation(int answer, bool isAlways)
    {
        if ((answer & LocationIsTurnedOff) != 0)
        {
            return PermissionStatus.Disabled;
        }

        var authorization = answer & 0xFF;
        if (isAlways && authorization == 4)
        {
            return (answer & WasAskedForAlways) != 0 ? PermissionStatus.Denied : PermissionStatus.Unknown;
        }

        var status = Of(Math.Min(authorization, 3));
        return status == PermissionStatus.Granted && (answer & LocationIsApproximate) != 0 ? PermissionStatus.Limited : status;
    }

    // UNAuthorizationStatus: 0 not asked, 1 denied, 2 authorized, 3 provisional (they come quietly), 4 for an App Clip.
    public static PermissionStatus OfNotifications(int answer)
    {
        return answer switch
        {
            0 => PermissionStatus.Unknown,
            1 => PermissionStatus.Denied,
            3 => PermissionStatus.Limited,
            _ => PermissionStatus.Granted,
        };
    }

    // CMAuthorizationStatus and CBManagerAuthorization, and as Permissions.swift numbers the microphone's.
    public static PermissionStatus Of(int answer)
    {
        return answer switch
        {
            0 => PermissionStatus.Unknown,
            1 => PermissionStatus.Restricted,
            2 => PermissionStatus.Denied,
            _ => PermissionStatus.Granted,
        };
    }
}
