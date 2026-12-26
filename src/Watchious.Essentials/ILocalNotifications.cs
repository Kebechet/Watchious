namespace Watchious.Essentials;

/// <summary>Notifications the watch app posts itself, now or at a time (a reminder), without a server.</summary>
/// <remarks>
/// They show while the app is open too, and a scheduled one survives a restart of the watch. Showing one asks for the
/// permission first if the user hasn't answered yet, and throws PermissionException when it's denied. ⚠️ Not for a short rest
/// timer in an open app: time that in the app and play a haptic (IHaptics).
/// </remarks>
public interface ILocalNotifications
{
    /// <summary>The user tapped a notification.</summary>
    /// <remarks>
    /// Raised after the app's INotificationHandler. In an app without a handler, one that came before the event had a
    /// subscriber, such as the tap that started the app, is raised as soon as it has one.
    /// </remarks>
    event EventHandler<NotificationTappedEventArgs>? NotificationTapped;

    /// <summary>The user tapped an action of a notification.</summary>
    /// <remarks>Raised after the app's INotificationHandler, as NotificationTapped.</remarks>
    event EventHandler<NotificationActionEventArgs>? ActionInvoked;

    /// <summary>Whether this device shows notifications. True on both watches and in the preview.</summary>
    bool IsSupported { get; }

    /// <summary>Whether a scheduled notification comes at its time.</summary>
    /// <remarks>
    /// Without it, Wear OS may deliver one up to an hour late. Always true on watchOS. On Wear OS the app asks for exact alarms
    /// with the MSBuild property WatchiousExactAlarms: Schedule, which the user allows in Settings
    /// (RequestExactAlarmPermissionAsync), or Use, granted at install, which Google Play accepts only from alarm, timer and
    /// calendar apps.
    /// </remarks>
    bool CanScheduleExactAlarms { get; }

    /// <summary>Asks the user to allow notifications, if they haven't answered yet. ShowAsync does it by itself.</summary>
    /// <returns>True when notifications are allowed.</returns>
    Task<bool> RequestPermissionAsync();

    /// <summary>
    /// Opens the watch's settings, where the user allows exact alarms. What is already scheduled becomes exact too.
    /// </summary>
    /// <returns>CanScheduleExactAlarms, once the user is back.</returns>
    Task<bool> RequestExactAlarmPermissionAsync();

    /// <summary>
    /// Shows a notification now, or schedules it for its NotifyTime. One with the Id of an earlier notification replaces it.
    /// </summary>
    /// <param name="notification">The notification.</param>
    /// <returns>A task that ends once the watch has it.</returns>
    /// <exception cref="PermissionException">The user doesn't allow notifications.</exception>
    Task ShowAsync(LocalNotification notification);

    /// <summary>The notifications that haven't come yet.</summary>
    /// <returns>The notifications, each with the time it comes next as its NotifyTime.</returns>
    Task<IReadOnlyList<LocalNotification>> GetPendingAsync();

    /// <summary>Takes a notification back, whether it is shown or scheduled.</summary>
    /// <param name="id">The notification's Id.</param>
    void Cancel(int id);

    /// <summary>Takes all of the app's notifications back.</summary>
    void CancelAll();
}

/// <summary>A notification that the watch app posts itself.</summary>
/// <param name="Id">A number of the app's own, to replace or cancel it with.</param>
/// <param name="Title">The first line.</param>
/// <param name="Body">The text.</param>
/// <param name="NotifyTime">When it comes. Null shows it now.</param>
public sealed record LocalNotification(int Id, string Title, string? Body = null, DateTimeOffset? NotifyTime = null)
{
    /// <summary>A second line under the Title.</summary>
    public string? Subtitle { get; init; }

    /// <summary>
    /// The path of a picture to show, such as one in IFileSystem.AppDataDirectory. A picture that can't be read is left out.
    /// </summary>
    public string? ImagePath { get; init; }

    /// <summary>
    /// The messages of a chat, newest message last. Only Wear OS shows them; watchOS shows the Title and the Body.
    /// </summary>
    public IReadOnlyList<NotificationMessage>? Messages { get; init; }

    /// <summary>A name for notifications that belong together. The ones with the same Group are stacked.</summary>
    public string? Group { get; init; }

    /// <summary>
    /// The notification's kind, which decides how much it interrupts: a channel added with builder.ConfigureNotifications.
    /// </summary>
    public string? ChannelId { get; init; }

    /// <summary>Whether it comes again and again.</summary>
    /// <remarks>
    /// Daily and Weekly repeat at the time of day (and on the day of the week) of NotifyTime. Interval comes for the first time
    /// after one RepeatInterval, of at least a minute, and has no NotifyTime.
    /// </remarks>
    public NotificationRepeat Repeat { get; init; }

    /// <summary>The time between two of them, for a Repeat of Interval.</summary>
    public TimeSpan? RepeatInterval { get; init; }

    /// <summary>
    /// The page a tap opens, such as Routes.Detail(id: 7). Without one a tap opens the app as the user left it.
    /// </summary>
    public string? Route { get; init; }

    /// <summary>The app's own values, which come back with a tap or an action.</summary>
    public IReadOnlyDictionary<string, string>? Data { get; init; }

    /// <summary>The notification's actions: a category added with builder.ConfigureNotifications.</summary>
    public string? CategoryId { get; init; }

    /// <summary>Whether it is left out when its time came while the watch was off.</summary>
    /// <remarks>Wear OS: without this, one whose time came while the watch was off shows after the watch starts.</remarks>
    public bool DropIfMissed { get; init; }

    /// <summary>Wear OS: an id that the watch and the phone share.</summary>
    /// <remarks>
    /// Dismissing it also dismisses the phone app's notification with the same dismissal id
    /// (NotificationCompat.WearableExtender.setDismissalId there), and the other way round.
    /// </remarks>
    public string? DismissalId { get; init; }
}

/// <summary>How a notification repeats.</summary>
public enum NotificationRepeat
{
    /// <summary>It comes once.</summary>
    None,

    /// <summary>Each day at the same time.</summary>
    Daily,

    /// <summary>Each week on the same day, at the same time.</summary>
    Weekly,

    /// <summary>Again after each RepeatInterval.</summary>
    Interval,
}

/// <summary>One message of a chat.</summary>
/// <param name="Sender">Who wrote it.</param>
/// <param name="Text">What they wrote.</param>
/// <param name="Time">When it was sent.</param>
public sealed record NotificationMessage(string Sender, string Text, DateTimeOffset Time);
