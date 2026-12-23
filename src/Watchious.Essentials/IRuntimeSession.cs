namespace Watchious.Essentials;

// Keeps the app running after the user lowers the wrist, for one thing they started: a meditation, an exercise, an alarm. An
// app has one kind of session, which its csproj names:
//     <WatchiousRuntimeSession>Mindfulness</WatchiousRuntimeSession>
// watchOS runs an extended runtime session. It lasts 10 minutes for SelfCare, an hour for Mindfulness and PhysicalTherapy, and
// 30 minutes from its start for SmartAlarm. SelfCare and Mindfulness also end when the user leaves the app. Wear OS runs a
// foreground service with an ongoing activity on the watch face until the app stops it, a SmartAlarm for 30 minutes too.
public interface IRuntimeSession
{
    // Null when the csproj names none.
    RuntimeSessionKind? Kind { get; }

    RuntimeSessionState State { get; }

    // The time is almost up. A SmartAlarm that hasn't rung by then rings now.
    event EventHandler? Expiring;

    event EventHandler<RuntimeSessionEndedEventArgs>? Ended;

    // The app has to be on the screen. A SmartAlarm needs the request's StartAt, and the other kinds start at once.
    Task StartAsync(RuntimeSessionRequest? request = null);

    // Ends the session, a ringing alarm, or cancels one that hasn't started. watchOS ends a SmartAlarm that has started only once
    // the app is on the screen.
    void Stop();

    // Rings a SmartAlarm that has started: taps the wrist again and again until Stop, or until the user stops it on the watch's
    // own alarm screen, which appears when the app isn't on the screen. Wear OS vibrates strongly whatever the haptic.
    void NotifyUser(HapticFeedback haptic = HapticFeedback.Notification, TimeSpan? repeatEvery = null);
}

public enum RuntimeSessionKind
{
    SelfCare,
    Mindfulness,
    PhysicalTherapy,
    SmartAlarm,
}

public enum RuntimeSessionState
{
    None,
    // A SmartAlarm waits for its StartAt.
    Scheduled,
    Running,
}

public sealed record RuntimeSessionRequest
{
    // When a SmartAlarm starts, also when the app is closed then. watchOS takes the next 36 hours only.
    public DateTimeOffset? StartAt { get; init; }

    // Shown by Wear OS under the app's name, on the watch face and when the alarm rings. watchOS has its own texts.
    public string? Text { get; init; }

    // The page that a ringing SmartAlarm opens. Wear OS also opens it when the user taps the ongoing activity.
    public string? Route { get; init; }
}

public enum RuntimeSessionEndReason
{
    // By the app or the user.
    Stopped,
    Expired,
    // The user left the app, which ends SelfCare and Mindfulness on watchOS.
    LeftApp,
    // The watch needed the battery or the processor for something else.
    System,
    // Also a SmartAlarm that watchOS forgot, as it does when the app is updated: set it again if it is still wanted.
    Failed,
}

public sealed class RuntimeSessionEndedEventArgs(RuntimeSessionEndReason reason) : EventArgs
{
    public RuntimeSessionEndReason Reason { get; } = reason;
}

// Runs when a SmartAlarm starts, also when that starts the app:
//     builder.Services.AddSingleton<IRuntimeSessionHandler, WakeUp>();
// The app then has 30 minutes to find a good moment for NotifyUser, such as when the user moves. Without a handler, or when it
// throws, the alarm rings at once. Called on a thread pool thread.
public interface IRuntimeSessionHandler
{
    Task OnStartedAsync(IRuntimeSession session);
}
