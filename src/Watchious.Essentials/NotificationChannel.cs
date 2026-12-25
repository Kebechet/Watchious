namespace Watchious.Essentials;

// A kind of notification, such as reminders or messages, added with builder.ConfigureNotifications. On Wear OS it is a
// notification channel, which the user finds under its Name in the watch's settings and can mute on its own. ⚠️ Android keeps
// a channel's Level and sound from the first time the app ran with it: to change them, give the channel another Id.
public sealed record NotificationChannel(string Id, string Name)
{
    public string? Description { get; init; }

    public NotificationInterruptionLevel Level { get; init; }

    // Neither a sound nor a vibration.
    public bool IsSilent { get; init; }

    // A sound of the app's own by its name, on Wear OS: "chime" for <WatchiousNotificationSound Include="Resources/Sounds/chime.wav" />
    // in the project. An Apple Watch plays its own sound, as watchOS lets an app choose none.
    public string? Sound { get; init; }
}

public enum NotificationInterruptionLevel
{
    // Lights the screen, with a sound and a vibration.
    Active,

    // Only in the list of notifications.
    Passive,

    // ⚠️ watchOS lets it through a Focus only for an app with the entitlement com.apple.developer.usernotifications.time-sensitive.
    // As Active on Wear OS, where only the user can let a channel through Do Not Disturb.
    TimeSensitive,

    // ⚠️ watchOS plays its sound also on a muted watch, only for an app with the entitlement
    // com.apple.developer.usernotifications.critical-alerts, which Apple has to approve. As Active on Wear OS.
    Critical,
}
