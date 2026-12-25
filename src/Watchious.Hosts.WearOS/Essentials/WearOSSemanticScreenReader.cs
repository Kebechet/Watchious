using Android.Content;
using Android.Views.Accessibility;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

internal sealed class WearOSSemanticScreenReader(Context context) : ISemanticScreenReader
{
    private readonly AccessibilityManager? _accessibility = context.GetSystemService(Context.AccessibilityService) as AccessibilityManager;

    public void Announce(string text)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(text);
        // Android throws when nobody listens.
        if (_accessibility is null || !_accessibility.IsEnabled)
        {
            return;
        }

        // Android 16 deprecated it in favor of live regions, for which the text would have to be on the screen. TalkBack still says it.
        using var announcement = new AccessibilityEvent();
        announcement.EventType = EventTypes.Announcement;
        announcement.PackageName = context.PackageName;
        announcement.Text?.Add(new Java.Lang.String(text));
        _accessibility.SendAccessibilityEvent(announcement);
    }
}
