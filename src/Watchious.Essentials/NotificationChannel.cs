namespace Watchious.Essentials;

/// <summary>A kind of notification, such as reminders or messages, added with builder.ConfigureNotifications.</summary>
/// <remarks>
/// On Wear OS it is a notification channel, which the user finds under its Name in the watch's settings and can mute on its
/// own. ⚠️ Android keeps a channel's Level and sound from the first time the app ran with it: to change them, give the channel
/// another Id.
/// </remarks>
/// <param name="Id">The id for LocalNotification.ChannelId.</param>
/// <param name="Name">The name that the user sees in the settings of a Wear OS watch.</param>
public sealed record NotificationChannel(string Id, string Name)
{
    /// <summary>What these notifications are about, for the settings of a Wear OS watch.</summary>
    public string? Description { get; init; }

    /// <summary>How much they interrupt the user. Active by default.</summary>
    public NotificationInterruptionLevel Level { get; init; }

    /// <summary>Whether they come with neither a sound nor a vibration.</summary>
    public bool IsSilent { get; init; }

    /// <summary>
    /// A sound of the app's own by its name, on Wear OS: "chime" for &lt;WatchiousNotificationSound
    /// Include="Resources/Sounds/chime.wav" /&gt; in the project.
    /// </summary>
    /// <remarks>
    /// An Apple Watch plays its own sound, as watchOS lets an app choose none.
    /// </remarks>
    public string? Sound { get; init; }
}

/// <summary>How much a notification interrupts the user.</summary>
public enum NotificationInterruptionLevel
{
    /// <summary>Lights the screen, with a sound and a vibration.</summary>
    Active,

    /// <summary>Only in the list of notifications.</summary>
    Passive,

    /// <summary>For what can't wait.</summary>
    /// <remarks>
    /// ⚠️ watchOS lets it through a Focus only for an app with the entitlement
    /// com.apple.developer.usernotifications.time-sensitive. As Active on Wear OS, where only the user can let a channel
    /// through Do Not Disturb.
    /// </remarks>
    TimeSensitive,

    /// <summary>For an emergency.</summary>
    /// <remarks>
    /// ⚠️ watchOS plays its sound also on a muted watch, only for an app with the entitlement
    /// com.apple.developer.usernotifications.critical-alerts, which Apple has to approve. As Active on Wear OS.
    /// </remarks>
    Critical,
}
