using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// SwiftUI's scene phase, which the host reports as it changes (platforms/watchOS/Host/AppState.swift).
internal sealed class WatchOSAppLifecycle : IAppLifecycle, IDisposable
{
    private readonly WatchEvents _events;

    public WatchOSAppLifecycle(WatchEvents events)
    {
        _events = events;
        WatchOSCallbacks.AppLifecycle = this;
    }

    public AppState State => (AppState)WatchOSNative.AppState();

    public event EventHandler<AppStateChangedEventArgs>? StateChanged;

    public void Dispose()
    {
        if (WatchOSCallbacks.AppLifecycle == this)
        {
            WatchOSCallbacks.AppLifecycle = null;
        }
    }

    internal void OnNativeState(int state)
    {
        _events.Raise(StateChanged, this, new AppStateChangedEventArgs((AppState)state));
    }
}

// SwiftUI's isLuminanceReduced: watchOS dims every app on the always-on display.
internal sealed class WatchOSAmbientMode : IAmbientMode, IDisposable
{
    private readonly WatchEvents _events;

    public WatchOSAmbientMode(WatchEvents events)
    {
        _events = events;
        WatchOSCallbacks.AmbientMode = this;
    }

    public bool IsSupported => true;

    public bool IsAmbient => WatchOSNative.IsLuminanceReduced() != 0;

    public event EventHandler<AmbientModeChangedEventArgs>? AmbientModeChanged;

    public event EventHandler? AmbientTick;

    public void Dispose()
    {
        if (WatchOSCallbacks.AmbientMode == this)
        {
            WatchOSCallbacks.AmbientMode = null;
        }
    }

    internal void OnNativeAmbient(bool isAmbient)
    {
        _events.Raise(AmbientModeChanged, this, new AmbientModeChangedEventArgs(isAmbient));
    }

    internal void OnNativeAmbientTick()
    {
        _events.Raise(AmbientTick, this);
    }
}

// What SwiftUI's environment says (platforms/watchOS/Host/Accessibility.swift).
internal sealed class WatchOSAccessibilitySettings : IAccessibilitySettings, IDisposable
{
    private readonly WatchEvents _events;

    public WatchOSAccessibilitySettings(WatchEvents events)
    {
        _events = events;
        WatchOSCallbacks.AccessibilitySettings = this;
    }

    public event EventHandler? SettingsChanged;

    public bool IsReduceMotionEnabled => Current.HasFlag(Settings.ReduceMotion);

    public bool IsReduceTransparencyEnabled => Current.HasFlag(Settings.ReduceTransparency);

    public bool IsHighContrastEnabled => Current.HasFlag(Settings.HighContrast);

    public bool IsScreenReaderEnabled => Current.HasFlag(Settings.ScreenReader);

    private static Settings Current => (Settings)WatchOSNative.AccessibilitySettings();

    public void Dispose()
    {
        if (WatchOSCallbacks.AccessibilitySettings == this)
        {
            WatchOSCallbacks.AccessibilitySettings = null;
        }
    }

    internal void OnNativeChanged()
    {
        _events.Raise(SettingsChanged, this);
    }

    [Flags]
    private enum Settings
    {
        ReduceMotion = 1,
        ReduceTransparency = 2,
        HighContrast = 4,
        ScreenReader = 8,
    }
}

// The Keychain (platforms/watchOS/Host/SecureStorage.swift).
internal sealed class WatchOSSecureStorage : ISecureStorage
{
    public Task<string?> GetAsync(string key)
    {
        return Task.FromResult(WatchOSNative.TakeString(WatchOSNative.SecureGet(key)));
    }

    public Task SetAsync(string key, string value)
    {
        var status = WatchOSNative.SecureSet(key, value);
        if (status != 0)
        {
            throw new InvalidOperationException($"The Keychain didn't store the value (OSStatus {status}).");
        }

        return Task.CompletedTask;
    }

    public bool Remove(string key)
    {
        return WatchOSNative.SecureRemove(key) != 0;
    }

    public void RemoveAll()
    {
        WatchOSNative.SecureRemoveAll();
    }
}

// UNUserNotificationCenter (platforms/watchOS/Host/Notifications.swift).
