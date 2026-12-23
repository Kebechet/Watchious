namespace Watchious.Essentials;

// Notifications the watch app posts itself, now or at a time (a reminder), without a server. They show while the app is
// open too, and a scheduled one survives a restart of the watch. Showing one asks for the permission first if the user
// hasn't answered yet, and throws PermissionException when it's denied.
// ⚠️ Not for a short rest timer in an open app: time that in the app and play a haptic (IHaptics).
public interface ILocalNotifications
{
    // The user tapped a notification or one of its actions (LocalNotification.CategoryId). Raised after the app's
    // INotificationHandler. In an app without a handler, one that came before the event had a subscriber, such as the tap
    // that started the app, is raised as soon as it has one.
    event EventHandler<NotificationTappedEventArgs>? NotificationTapped;

    event EventHandler<NotificationActionEventArgs>? ActionInvoked;

    bool IsSupported { get; }

    // Whether a scheduled notification comes at its time. Without it, Wear OS may deliver one up to an hour late. Always true
    // on watchOS. On Wear OS the app asks for exact alarms with the MSBuild property WatchiousExactAlarms: Schedule, which
    // the user allows in Settings (RequestExactAlarmPermissionAsync), or Use, granted at install, which Google Play accepts
    // only from alarm, timer and calendar apps.
    bool CanScheduleExactAlarms { get; }

    Task<bool> RequestPermissionAsync();

    // Opens the watch's settings, where the user allows exact alarms, and returns CanScheduleExactAlarms once the user is
    // back. What is already scheduled becomes exact too.
    Task<bool> RequestExactAlarmPermissionAsync();

    // A notification with the Id of an earlier one replaces it.
    Task ShowAsync(LocalNotification notification);

    void Cancel(int id);

    void CancelAll();
}

// NotifyTime null shows it now.
public sealed record LocalNotification(int Id, string Title, string? Body = null, DateTimeOffset? NotifyTime = null)
{
    // The page a tap opens, such as Routes.Detail(id: 7). Without one a tap opens the app as the user left it.
    public string? Route { get; init; }

    // The app's own values, which come back with a tap or an action.
    public IReadOnlyDictionary<string, string>? Data { get; init; }

    // The notification's actions: a category added with builder.ConfigureNotifications.
    public string? CategoryId { get; init; }

    // Wear OS: one whose time came while the watch was off shows after the watch starts. With this it doesn't show at all.
    public bool DropIfMissed { get; init; }
}
