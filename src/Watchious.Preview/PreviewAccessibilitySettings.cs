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
        watch.AccessibilityChanged += OnAccessibilityChanged;
    }

    public event EventHandler? SettingsChanged;

    public bool IsReduceMotionEnabled => _watch.Accessibility.HasFlag(PreviewAccessibility.ReduceMotion);

    public bool IsReduceTransparencyEnabled => _watch.Accessibility.HasFlag(PreviewAccessibility.ReduceTransparency);

    public bool IsHighContrastEnabled => _watch.Accessibility.HasFlag(PreviewAccessibility.HighContrast);

    public bool IsScreenReaderEnabled => _watch.Accessibility.HasFlag(PreviewAccessibility.ScreenReader);

    public void Dispose()
    {
        _watch.AccessibilityChanged -= OnAccessibilityChanged;
    }

    private void OnAccessibilityChanged()
    {
        _events.Raise(SettingsChanged, this);
    }
}
