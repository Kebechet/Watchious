using System.Collections.Concurrent;
using System.Text.Json;
using Watchious.Essentials;
using Watchious.Hosts.watchOS.Essentials;
using Watchious.Hosts.WearOS.Essentials;

namespace Watchious.Preview;

// In live mode the watch itself asks the user, for what its live host can. The page answers the rest.
internal abstract class LivePermissions(PreviewWatch watch, PreviewPermissions simulated) : IPermissions
{
    public static IPermissions Create(PreviewWatch watch, PreviewPermissions simulated)
    {
        return watch.Live is null ? simulated
            : watch.Platform == PreviewPlatform.watchOS ? new LiveWatchOSPermissions(watch, watch.Live, simulated)
            : new LiveWearOSPermissions(watch, watch.Live, simulated);
    }

    public Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        var permission = new TPermission();
        return IsAskedByWatch(permission) ? CheckAsync(permission) : simulated.CheckStatusAsync<TPermission>();
    }

    public Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        var permission = new TPermission();
        return IsAskedByWatch(permission) ? RequestAsync(permission) : simulated.RequestAsync<TPermission>();
    }

    public bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        var permission = new TPermission();
        return IsAskedByWatch(permission) ? IsAskedAgain(permission) : simulated.ShouldShowRationale<TPermission>();
    }

    // The live host's features that it takes. Empty when it is never the watch that asks.
    protected abstract IReadOnlyCollection<string> GetFeatures(Permissions.BasePermission permission);

    protected abstract Task<PermissionStatus> CheckAsync(Permissions.BasePermission permission);

    protected abstract Task<PermissionStatus> RequestAsync(Permissions.BasePermission permission);

    protected abstract bool IsAskedAgain(Permissions.BasePermission permission);

    private bool IsAskedByWatch(Permissions.BasePermission permission)
    {
        var features = GetFeatures(permission);
        return features.Count > 0 && features.All(feature => watch.Find(feature) == FeatureSource.Watch);
    }
}

// The live host (LivePermissions.kt) says of each of Android's permissions whether the user gave or refused it.
internal sealed class LiveWearOSPermissions(PreviewWatch watch, LiveWatch live, PreviewPermissions simulated) : LivePermissions(watch, simulated)
{
    private const string Precise = "android.permission.ACCESS_FINE_LOCATION";
    private const string Approximate = "android.permission.ACCESS_COARSE_LOCATION";
    private const string Background = "android.permission.ACCESS_BACKGROUND_LOCATION";
    private const string Activity = "android.permission.ACTIVITY_RECOGNITION";
    private const string Notifications = "android.permission.POST_NOTIFICATIONS";

    // By the permission's name, as the watch's last answer said: ShouldShowRationale can't wait for a new one.
    private readonly ConcurrentDictionary<string, bool> _isAskedAgain = new();

    protected override IReadOnlyCollection<string> GetFeatures(Permissions.BasePermission permission)
    {
        return permission is Permissions.LocationAlways ? [Precise, Approximate, Background] : GetNames(permission);
    }

    protected override async Task<PermissionStatus> CheckAsync(Permissions.BasePermission permission)
    {
        var answer = await live.AskAsync("permissions.check", new { names = GetFeatures(permission) });
        return Read(permission, answer);
    }

    protected override async Task<PermissionStatus> RequestAsync(Permissions.BasePermission permission)
    {
        var status = await CheckAsync(permission);
        if (status is PermissionStatus.Granted or PermissionStatus.Disabled)
        {
            return status;
        }

        if (permission is not Permissions.LocationAlways)
        {
            return await AskAsync(permission);
        }

        // Android refuses both in one question.
        var whenInUse = await RequestAsync(new Permissions.LocationWhenInUse());
        return whenInUse is PermissionStatus.Granted or PermissionStatus.Limited ? await AskAsync(permission) : whenInUse;
    }

    protected override bool IsAskedAgain(Permissions.BasePermission permission)
    {
        return _isAskedAgain.GetValueOrDefault(permission.GetType().Name);
    }

    // What Android asks the user for.
    private static string[] GetNames(Permissions.BasePermission permission)
    {
        return permission switch
        {
            Permissions.LocationWhenInUse => [Precise, Approximate],
            Permissions.LocationAlways => [Background],
            Permissions.Motion => [Activity],
            Permissions.PostNotifications => [Notifications],
            _ => [],
        };
    }

    private async Task<PermissionStatus> AskAsync(Permissions.BasePermission permission)
    {
        await live.AskAsync("permissions.request", new { names = GetNames(permission) });
        return await CheckAsync(permission);
    }

    // {"isLocationOn": true, "permissions": {"android.permission.ACCESS_FINE_LOCATION": {"status": "Denied", "isAskedAgain": true}}}
    private PermissionStatus Read(Permissions.BasePermission permission, JsonElement answer)
    {
        var permissions = answer.GetProperty("permissions");
        var status = permission switch
        {
            Permissions.LocationWhenInUse => ReadLocation(),
            Permissions.LocationAlways => WearOSPermissionStatus.OfBackgroundLocation(ReadLocation(), ReadStatus(Background)),
            _ => ReadStatus(GetNames(permission).Single()),
        };
        _isAskedAgain[permission.GetType().Name] = status == PermissionStatus.Denied
            && GetNames(permission).Any(name => permissions.GetProperty(name).GetProperty("isAskedAgain").GetBoolean());
        return status;

        PermissionStatus ReadLocation()
        {
            return WearOSPermissionStatus.OfLocation(answer.GetProperty("isLocationOn").GetBoolean(), ReadStatus(Precise), ReadStatus(Approximate));
        }

        PermissionStatus ReadStatus(string name)
        {
            return Enum.Parse<PermissionStatus>(permissions.GetProperty(name).GetProperty("status").GetString()!);
        }
    }
}

// The live host (LiveWatch.swift) answers with Apple's own numbers. It has the code for what the app's project declares.
internal sealed class LiveWatchOSPermissions(PreviewWatch watch, LiveWatch live, PreviewPermissions simulated) : LivePermissions(watch, simulated)
{
    protected override IReadOnlyCollection<string> GetFeatures(Permissions.BasePermission permission)
    {
        return permission switch
        {
            Permissions.LocationWhenInUse => ["Permissions.LocationWhenInUse"],
            Permissions.LocationAlways => ["Permissions.LocationAlways"],
            Permissions.PostNotifications => ["Permissions.PostNotifications"],
            Permissions.Motion => ["Permissions.Motion"],
            Permissions.Microphone => ["Permissions.Microphone"],
            Permissions.Bluetooth => ["Permissions.Bluetooth"],
            _ => [],
        };
    }

    protected override Task<PermissionStatus> CheckAsync(Permissions.BasePermission permission)
    {
        return AskAsync("permissions.check", permission);
    }

    protected override Task<PermissionStatus> RequestAsync(Permissions.BasePermission permission)
    {
        return AskAsync("permissions.request", permission);
    }

    protected override bool IsAskedAgain(Permissions.BasePermission permission)
    {
        return false;
    }

    private async Task<PermissionStatus> AskAsync(string api, Permissions.BasePermission permission)
    {
        var answer = await live.AskAsync(api, new { permission = GetFeatures(permission).Single() });
        var number = answer.GetInt32();
        return permission switch
        {
            Permissions.LocationWhenInUse => WatchOSPermissionStatus.OfLocation(number, isAlways: false),
            Permissions.LocationAlways => WatchOSPermissionStatus.OfLocation(number, isAlways: true),
            Permissions.PostNotifications => WatchOSPermissionStatus.OfNotifications(number),
            _ => WatchOSPermissionStatus.Of(number),
        };
    }
}
