using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// What Android tells about a permission, as MAUI's statuses.
internal static class WearOSPermissionStatus
{
    public static PermissionStatus Of(bool isGranted, bool isRefused)
    {
        return isGranted ? PermissionStatus.Granted : isRefused ? PermissionStatus.Denied : PermissionStatus.Unknown;
    }

    // One permission of the app can be several of Android's, and needs them all.
    public static PermissionStatus OfAll(IReadOnlyCollection<PermissionStatus> statuses)
    {
        return statuses.Contains(PermissionStatus.Denied) ? PermissionStatus.Denied
            : statuses.Contains(PermissionStatus.Unknown) ? PermissionStatus.Unknown
            : PermissionStatus.Granted;
    }

    // Since Android 12 the user can allow the approximate location alone.
    public static PermissionStatus OfLocation(bool isTurnedOn, PermissionStatus precise, PermissionStatus approximate)
    {
        if (!isTurnedOn)
        {
            return PermissionStatus.Disabled;
        }

        return precise != PermissionStatus.Granted && approximate == PermissionStatus.Granted ? PermissionStatus.Limited : OfAll([precise, approximate]);
    }

    // In the background Android gives only the location that the app has while the user uses it.
    public static PermissionStatus OfBackgroundLocation(PermissionStatus whenInUse, PermissionStatus background)
    {
        var isAllowedInUse = whenInUse is PermissionStatus.Granted or PermissionStatus.Limited;
        return isAllowedInUse && background != PermissionStatus.Granted ? background : whenInUse;
    }
}
