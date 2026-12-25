using Watchious.Essentials;

namespace Watchious.Preview;

// By the names that the page has for its switches.
[Flags]
internal enum PreviewAccessibility
{
    None = 0,
    ReduceMotion = 1,
    ReduceTransparency = 2,
    HighContrast = 4,
    ScreenReader = 8,
}

// What the page's switches turn on.
internal sealed class PreviewAccessibilitySettings : IAccessibilitySettings, IDisposable
{
    private readonly PreviewWatch _watch;
    private readonly WatchEvents _events;

    public PreviewAccessibilitySettings(PreviewWatch watch, WatchEvents events)
    {
        _watch = watch;
        _events = events;
        watch.SettingsChanged += OnSettingsChanged;
    }

    public event EventHandler? SettingsChanged;

    public bool IsReduceMotionEnabled => IsOn(PreviewAccessibility.ReduceMotion);

    public bool IsReduceTransparencyEnabled => IsOn(PreviewAccessibility.ReduceTransparency);

    public bool IsHighContrastEnabled => IsOn(PreviewAccessibility.HighContrast);

    public bool IsScreenReaderEnabled => IsOn(PreviewAccessibility.ScreenReader);

    public void Dispose()
    {
        _watch.SettingsChanged -= OnSettingsChanged;
    }

    private bool IsOn(PreviewAccessibility setting)
    {
        return _watch.Settings.Accessibility.HasFlag(setting);
    }

    private void OnSettingsChanged(PreviewSettings previous)
    {
        if (previous.Accessibility != _watch.Settings.Accessibility)
        {
            _events.Raise(SettingsChanged, this);
        }
    }
}
