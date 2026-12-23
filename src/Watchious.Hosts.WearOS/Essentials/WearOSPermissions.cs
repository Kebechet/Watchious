using System.Collections.Concurrent;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// Runtime permissions through the app's activity, which hands the answers back in OnRequestPermissionsResult. Without one
// only a permission the app already has can be used.
internal sealed class WearOSPermissions : IDisposable
{
    // Request codes must fit in 16 bits; this range stays clear of codes an app might use itself.
    private const int FirstRequestCode = 0x7300;

    private readonly ConcurrentDictionary<int, TaskCompletionSource<bool>> _pending = new();
    // Android answers a request made while another one's dialog is open at once, with no grants, as if the user had
    // cancelled it: requests wait for each other.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private readonly WearOSScreen _screen;
    private int _lastRequestCode = FirstRequestCode;

    public WearOSPermissions(WearOSScreen screen)
    {
        _screen = screen;
        screen.ActivityChanged += OnActivityChanged;
    }

    public void Dispose()
    {
        _screen.ActivityChanged -= OnActivityChanged;
    }

    // Whether the app's manifest, with those of its packages merged in, asks for the permission.
    public static bool IsDeclared(string permission)
    {
        var context = Application.Context;
        var package = context.PackageManager!.GetPackageInfo(context.PackageName!, PackageInfoFlags.Permissions);
        return package?.RequestedPermissions?.Contains(permission) ?? false;
    }

    public bool IsAnyGranted(params string[] permissions)
    {
        return permissions.Any(permission => Application.Context.CheckSelfPermission(permission) == Permission.Granted);
    }

    // True when at least one of them ends up granted: location works with an approximate (coarse) grant too. A
    // permission the app's manifest doesn't declare is denied without asking.
    public async Task<bool> RequestAnyAsync(params string[] permissions)
    {
        if (IsAnyGranted(permissions))
        {
            return true;
        }

        await _oneAtATime.WaitAsync();
        try
        {
            // The request this one waited for may have granted it.
            if (IsAnyGranted(permissions))
            {
                return true;
            }

            return await StartAsync((activity, requestCode) => activity.RequestPermissions(permissions, requestCode));
        }
        finally
        {
            _oneAtATime.Release();
        }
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

        result.TrySetResult(grantResults.Any(grant => grant == Permission.Granted));
        return true;
    }

    public bool OnActivityResult(int requestCode)
    {
        return _pending.TryRemove(requestCode, out var result) && result.TrySetResult(true);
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
}
