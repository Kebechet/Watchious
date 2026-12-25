using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// The numbers of WatchiousPermission in platforms/watchOS/Host/Permissions.swift.
internal enum WatchOSPermission
{
    LocationWhenInUse = 0,
    LocationAlways = 1,
    Notifications = 2,
    Microphone = 3,
    Bluetooth = 4,
    Motion = 5,
}

internal sealed class WatchOSPermissions(NotificationOptions notificationOptions) : IPermissions
{
    public Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return AskAsync(new TPermission(), WatchOSNative.PermissionStatus);
    }

    public Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        // The app can show critical alerts only when the first question asks for them too.
        var withCriticalAlerts = notificationOptions.Channels.Any(channel => channel.Level == NotificationInterruptionLevel.Critical) ? 1 : 0;
        return AskAsync(new TPermission(), (permission, token) => WatchOSNative.PermissionRequest(permission, withCriticalAlerts, token));
    }

    public bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return false;
    }

    private static async Task<PermissionStatus> AskAsync(Permissions.BasePermission permission, Action<int, long> start)
    {
        var (kind, declaration) = ToKind(permission);
        if (kind is null)
        {
            return PermissionStatus.Granted;
        }

        var answer = await WatchOSCallbacks.RunAsync(token => start((int)kind.Value, token));
        if (answer == WatchOSPermissionStatus.NotDeclared)
        {
            throw new PermissionException($"The app's project needs {declaration} to ask for this permission.");
        }

        return kind.Value switch
        {
            WatchOSPermission.LocationWhenInUse or WatchOSPermission.LocationAlways =>
                WatchOSPermissionStatus.OfLocation(answer, isAlways: kind.Value == WatchOSPermission.LocationAlways),
            WatchOSPermission.Notifications => WatchOSPermissionStatus.OfNotifications(answer),
            _ => WatchOSPermissionStatus.Of(answer),
        };
    }

    // Null for a permission that only Android has.
    private static (WatchOSPermission? Kind, string Declaration) ToKind(Permissions.BasePermission permission)
    {
        return permission switch
        {
            Permissions.LocationWhenInUse => (WatchOSPermission.LocationWhenInUse, Usage("Location")),
            Permissions.LocationAlways => (WatchOSPermission.LocationAlways, Usage("LocationAlways")),
            Permissions.PostNotifications => (WatchOSPermission.Notifications, ""),
            Permissions.Microphone => (WatchOSPermission.Microphone, Usage("Microphone")),
            Permissions.Bluetooth => (WatchOSPermission.Bluetooth, Usage("Bluetooth")),
            Permissions.Motion => (WatchOSPermission.Motion, Usage("Motion")),
            Permissions.AndroidPermission => (null, ""),
            _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, null),
        };

        static string Usage(string name)
        {
            return $"<WatchiousUsageDescription Include=\"{name}\" Text=\"...\" />";
        }
    }
}
