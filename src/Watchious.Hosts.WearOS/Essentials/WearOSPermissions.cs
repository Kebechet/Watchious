using System.Collections.Concurrent;
using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Locations;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// Runtime permissions through the app's activity, which hands the answers back in OnRequestPermissionsResult. Without one
// only a permission the app already has can be used.
internal sealed class WearOSPermissions : IPermissions, IRuntimePermissions, IDisposable
{
    // Request codes must fit in 16 bits; this range stays clear of codes an app might use itself.
    private const int FirstRequestCode = 0x7300;

    private const string RefusedPreferences = "watchious_refused_permissions";

    // True for an answer, false for a request that ended without one.
    private readonly ConcurrentDictionary<int, TaskCompletionSource<bool>> _pending = new();
    // Android answers a request made while another one's dialog is open at once, with no grants, as if the user had
    // cancelled it: requests wait for each other.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private readonly WearOSScreen _screen;
    private int _lastRequestCode = FirstRequestCode;
    private volatile bool _isScreenCovered;

    public WearOSPermissions(WearOSScreen screen)
    {
        _screen = screen;
        screen.ActivityChanged += OnActivityChanged;
    }

    // Android's own say (shouldShowRequestPermissionRationale) is false both before the first question and after the last
    // refusal, so the app keeps which permissions the user has refused.
    private static ISharedPreferences Refused => Application.Context.GetSharedPreferences(RefusedPreferences, FileCreationMode.Private)!;

    public void Dispose()
    {
        _screen.ActivityChanged -= OnActivityChanged;
    }

    public Task<PermissionStatus> CheckStatusAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        return Task.FromResult(GetStatus(new TPermission()));
    }

    public async Task<PermissionStatus> RequestAsync<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        var permission = new TPermission();
        var status = GetStatus(permission);
        if (status is PermissionStatus.Granted or PermissionStatus.Disabled)
        {
            return status;
        }

        var names = GetDeclaredNames(permission);
        if (permission is Permissions.LocationAlways)
        {
            var whenInUse = await RequestAsync<Permissions.LocationWhenInUse>();
            if (whenInUse is not (PermissionStatus.Granted or PermissionStatus.Limited))
            {
                return whenInUse;
            }
        }

        await RequestAsync(names);
        return GetStatus(permission);
    }

    public bool ShouldShowRationale<TPermission>()
        where TPermission : Permissions.BasePermission, new()
    {
        var permission = new TPermission();
        return GetStatus(permission) == PermissionStatus.Denied && GetDeclaredNames(permission).Any(ShouldShowRationale);
    }

    public bool IsDeclared(string permission)
    {
        var context = Application.Context;
        var package = context.PackageManager!.GetPackageInfo(context.PackageName!, PackageInfoFlags.Permissions);
        return package?.RequestedPermissions?.Contains(permission) ?? false;
    }

    // Asks also for the ones that are granted already: Android refuses a request for the precise location without the
    // approximate one.
    public Task<bool> RequestAsync(IReadOnlyCollection<string> permissions, CancellationToken cancellationToken = default)
    {
        // Cancelling stops waiting, but the next request still waits for this one's dialog.
        return permissions.All(IsGranted) ? Task.FromResult(false) : AskAsync([.. permissions]).WaitAsync(cancellationToken);
    }

    // Completes when the user is back from the settings.
    public async Task OpenSettingsAsync(Intent intent)
    {
        await _oneAtATime.WaitAsync();
        try
        {
            await StartAsync((activity, requestCode) => activity.StartActivityForResult(intent, requestCode));
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    public bool OnRequestPermissionsResult(int requestCode, Permission[] grantResults)
    {
        if (!_pending.TryRemove(requestCode, out var result))
        {
            return false;
        }

        // Without results the request was interrupted.
        result.TrySetResult(grantResults.Length > 0);
        return true;
    }

    public bool OnActivityResult(int requestCode)
    {
        return _pending.TryRemove(requestCode, out var result) && result.TrySetResult(true);
    }

    // Android's dialog is an activity of its own, and stops the app's.
    public void OnActivityStopped()
    {
        _isScreenCovered = true;
    }

    private async Task<bool> AskAsync(string[] permissions)
    {
        await _oneAtATime.WaitAsync();
        try
        {
            // The request this one waited for may have granted them.
            if (permissions.All(IsGranted))
            {
                return false;
            }

            _isScreenCovered = false;
            var isAnswered = await StartAsync((activity, requestCode) => activity.RequestPermissions(permissions, requestCode));
            var isDialogShown = _isScreenCovered;
            if (isAnswered)
            {
                RememberRefused(permissions, isDialogShown);
            }

            return isDialogShown;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    // Refused are those that Android would explain now, and all of a request that it answered by itself: the user refused them
    // for good, perhaps before this app kept anything. One whose dialog was closed without an answer is none of these.
    private void RememberRefused(string[] permissions, bool isDialogShown)
    {
        using var editor = Refused.Edit()!;
        foreach (var permission in permissions)
        {
            if (!IsGranted(permission) && (!isDialogShown || ShouldShowRationale(permission)))
            {
                editor.PutBoolean(permission, true);
            }
        }

        editor.Apply();
    }

    private Task<bool> StartAsync(Action<Activity, int> start)
    {
        var activity = _screen.Activity
            ?? throw new InvalidOperationException("Android asks for a permission on the app's screen, which isn't open.");
        var requestCode = FirstRequestCode + ((Interlocked.Increment(ref _lastRequestCode) - FirstRequestCode) % 0xFF);
        var result = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[requestCode] = result;
        activity.RunOnUiThread(() =>
        {
            try
            {
                start(activity, requestCode);
            }
            catch (ActivityNotFoundException exception)
            {
                _pending.TryRemove(requestCode, out _);
                result.TrySetException(new FeatureNotSupportedException($"This watch has no such settings: {exception.Message}"));
            }
        });
        return result.Task;
    }

    // An activity that went away with a dialog open never gets its answer.
    private void OnActivityChanged(Activity? activity)
    {
        foreach (var requestCode in _pending.Keys)
        {
            if (_pending.TryRemove(requestCode, out var result))
            {
                result.TrySetResult(false);
            }
        }
    }

    private PermissionStatus GetStatus(Permissions.BasePermission permission)
    {
        var names = GetDeclaredNames(permission);
        return permission switch
        {
            Permissions.LocationWhenInUse => GetLocationStatus(),
            Permissions.LocationAlways => WearOSPermissionStatus.OfBackgroundLocation(
                GetStatus(new Permissions.LocationWhenInUse()), GetBackgroundLocationStatus()),
            // There is nothing to ask for, but the user can still have turned the app's notifications off.
            Permissions.PostNotifications when !OperatingSystem.IsAndroidVersionAtLeast(33) =>
                WearOSPermissionStatus.Of(AreNotificationsEnabled(), isRefused: true),
            _ => WearOSPermissionStatus.OfAll([.. names.Select(GetStatus)]),
        };
    }

    private PermissionStatus GetStatus(string permission)
    {
        var isGranted = IsGranted(permission);
        var isRemembered = Refused.Contains(permission);
        if (isGranted && isRemembered)
        {
            using var editor = Refused.Edit()!;
            editor.Remove(permission)!.Apply();
        }

        return WearOSPermissionStatus.Of(isGranted, isRemembered || ShouldShowRationale(permission));
    }

    private PermissionStatus GetLocationStatus()
    {
        var manager = (LocationManager)Application.Context.GetSystemService(Context.LocationService)!;
        return WearOSPermissionStatus.OfLocation(
            manager.IsLocationEnabled, GetStatus(Manifest.Permission.AccessFineLocation), GetStatus(Manifest.Permission.AccessCoarseLocation));
    }

    // Android wants an explanation for this one before the first question too, so that says nothing about a refusal.
    private static PermissionStatus GetBackgroundLocationStatus()
    {
        const string Name = Manifest.Permission.AccessBackgroundLocation;
        return WearOSPermissionStatus.Of(IsGranted(Name), Refused.Contains(Name));
    }

    private static bool AreNotificationsEnabled()
    {
        return NotificationManager.FromContext(Application.Context)?.AreNotificationsEnabled() ?? false;
    }

    private static bool IsGranted(string permission)
    {
        return Application.Context.CheckSelfPermission(permission) == Permission.Granted;
    }

    private bool ShouldShowRationale(string permission)
    {
        return _screen.Activity?.ShouldShowRequestPermissionRationale(permission) ?? false;
    }

    // Android's names, as far as the app's manifest has them: of the location it may have the approximate one alone, and of
    // Bluetooth what the app uses.
    private string[] GetDeclaredNames(Permissions.BasePermission permission)
    {
        var (names, declaration) = GetNames(permission);
        string[] declared = [.. names.Where(IsDeclared)];
        var isMissing = permission is Permissions.AndroidPermission ? declared.Length < names.Count : declared.Length == 0 && names.Count > 0;
        return isMissing ? throw new PermissionException($"The app's project needs {declaration} to ask for this permission.") : declared;
    }

    private static (IReadOnlyCollection<string> Names, string Declaration) GetNames(Permissions.BasePermission permission)
    {
        return permission switch
        {
            Permissions.LocationWhenInUse => ([Manifest.Permission.AccessFineLocation, Manifest.Permission.AccessCoarseLocation], Usage("Location")),
            Permissions.LocationAlways => ([Manifest.Permission.AccessBackgroundLocation], Usage("LocationAlways")),
            Permissions.PostNotifications => (OperatingSystem.IsAndroidVersionAtLeast(33) ? [Manifest.Permission.PostNotifications] : [], ""),
            Permissions.Microphone => ([Manifest.Permission.RecordAudio], Usage("Microphone")),
            Permissions.Bluetooth => (GetBluetoothNames(), Usage("Bluetooth")),
            Permissions.Motion => ([Manifest.Permission.ActivityRecognition], Usage("Motion")),
            Permissions.AndroidPermission android => (
                android.RequiredPermissions,
                string.Join(" and ", android.RequiredPermissions.Select(name => $"<uses-permission android:name=\"{name}\" />")) + " in its AndroidManifest.xml"),
            _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, null),
        };

        static string Usage(string name)
        {
            return $"<WatchiousUsageDescription Include=\"{name}\" Text=\"...\" />";
        }
    }

    private static string[] GetBluetoothNames()
    {
        return OperatingSystem.IsAndroidVersionAtLeast(31)
            ? [Manifest.Permission.BluetoothConnect, Manifest.Permission.BluetoothScan]
            : [Manifest.Permission.Bluetooth];
    }
}
