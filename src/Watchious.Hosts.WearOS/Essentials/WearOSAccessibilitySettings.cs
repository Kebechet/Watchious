using System.Runtime.Versioning;
using Android.Content;
using Android.Database;
using Android.OS;
using Android.Provider;
using Android.Views.Accessibility;
using Watchious.Essentials;
using Action = System.Action;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSAccessibilitySettings : IAccessibilitySettings, IDisposable
{
    // Wear OS' own setting, which Wear Compose follows (LocalReduceMotion). Android has no name for it in its API.
    private const string ReduceMotion = "reduce_motion";

    private readonly Context _context;
    private readonly WatchEvents _events;
    private readonly AccessibilityManager? _accessibility;
    private readonly SettingsObserver _observer;
    private readonly ScreenReaderListener _screenReaderListener;
    private readonly HighContrastListener? _highContrastListener;
    private Values _lastValues;

    public WearOSAccessibilitySettings(Context context, WatchEvents events)
    {
        _context = context;
        _events = events;
        _accessibility = context.GetSystemService(Context.AccessibilityService) as AccessibilityManager;
        _lastValues = Current;
        _observer = new SettingsObserver(OnChanged);
        var resolver = context.ContentResolver!;
        resolver.RegisterContentObserver(Settings.Global.GetUriFor(ReduceMotion)!, false, _observer);
        resolver.RegisterContentObserver(Settings.Global.GetUriFor(Settings.Global.AnimatorDurationScale)!, false, _observer);
        _screenReaderListener = new ScreenReaderListener(OnChanged);
        _accessibility?.AddTouchExplorationStateChangeListener(_screenReaderListener);
        if (OperatingSystem.IsAndroidVersionAtLeast(36))
        {
            _highContrastListener = new HighContrastListener(OnChanged);
            _accessibility?.AddHighContrastTextStateChangeListener(context.MainExecutor!, _highContrastListener);
        }
    }

    public event EventHandler? SettingsChanged;

    public bool IsReduceMotionEnabled => Current.IsReduceMotionEnabled;

    public bool IsReduceTransparencyEnabled => false;

    public bool IsHighContrastEnabled => Current.IsHighContrastEnabled;

    public bool IsScreenReaderEnabled => Current.IsScreenReaderEnabled;

    private Values Current => new(
        IsReduceMotionOn(),
        OperatingSystem.IsAndroidVersionAtLeast(36) && _accessibility?.IsHighContrastTextEnabled is true,
        _accessibility?.IsTouchExplorationEnabled is true);

    public void Dispose()
    {
        _context.ContentResolver!.UnregisterContentObserver(_observer);
        _accessibility?.RemoveTouchExplorationStateChangeListener(_screenReaderListener);
        if (OperatingSystem.IsAndroidVersionAtLeast(36) && _highContrastListener is not null)
        {
            _accessibility?.RemoveHighContrastTextStateChangeListener(_highContrastListener);
        }
    }

    // Android's own setting for no animations gives them no time.
    private bool IsReduceMotionOn()
    {
        return IsWearReduceMotionOn() || Settings.Global.GetFloat(_context.ContentResolver, Settings.Global.AnimatorDurationScale, 1) == 0;
    }

    private bool IsWearReduceMotionOn()
    {
        try
        {
            return Settings.Global.GetInt(_context.ContentResolver, ReduceMotion, 0) == 1;
        }
        catch (Java.Lang.SecurityException)
        {
            // Wear OS 5 lets only apps for an older Android version read it. Wear Compose then takes it as off too.
            return false;
        }
    }

    // Main thread. Android also tells about changes that change none of them, such as an animation scale of 0.5.
    private void OnChanged()
    {
        var values = Current;
        if (values == _lastValues)
        {
            return;
        }

        _lastValues = values;
        _events.Raise(SettingsChanged, this);
    }

    private readonly record struct Values(bool IsReduceMotionEnabled, bool IsHighContrastEnabled, bool IsScreenReaderEnabled);

    private sealed class SettingsObserver(Action changed) : ContentObserver(new Handler(Looper.MainLooper!))
    {
        public override void OnChange(bool selfChange)
        {
            changed();
        }
    }

    private sealed class ScreenReaderListener(Action changed) : Java.Lang.Object, AccessibilityManager.ITouchExplorationStateChangeListener
    {
        public void OnTouchExplorationStateChanged(bool enabled)
        {
            changed();
        }
    }

    // A class of its own, as an older Android can't load one with an interface that it doesn't have.
    [SupportedOSPlatform("android36.0")]
    private sealed class HighContrastListener(Action changed) : Java.Lang.Object, AccessibilityManager.IHighContrastTextStateChangeListener
    {
        public void OnHighContrastTextStateChanged(bool enabled)
        {
            changed();
        }
    }
}
