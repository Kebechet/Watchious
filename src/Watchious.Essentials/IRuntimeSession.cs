namespace Watchious.Essentials;

/// <summary>
/// Keeps the app running after the user lowers the wrist, for one thing they started: a meditation, an exercise, an alarm.
/// </summary>
/// <remarks>
/// An app has one kind of session, which its csproj names:
/// <code>
/// &lt;WatchiousRuntimeSession&gt;Mindfulness&lt;/WatchiousRuntimeSession&gt;
/// </code>
/// watchOS runs an extended runtime session. It lasts 10 minutes for SelfCare, an hour for Mindfulness and PhysicalTherapy, and
/// 30 minutes from its start for SmartAlarm. SelfCare and Mindfulness also end when the user leaves the app. Wear OS runs a
/// foreground service with an ongoing activity on the watch face until the app stops it, a SmartAlarm for 30 minutes too.
/// </remarks>
public interface IRuntimeSession
{
    /// <summary>The app's kind of session. Null when the csproj names none.</summary>
    RuntimeSessionKind? Kind { get; }

    /// <summary>Whether a session runs.</summary>
    RuntimeSessionState State { get; }

    /// <summary>The time is almost up. A SmartAlarm that hasn't rung by then rings now.</summary>
    event EventHandler? Expiring;

    /// <summary>The session is over, and why. From now on the watch may stop the app again when the wrist goes down.</summary>
    event EventHandler<RuntimeSessionEndedEventArgs>? Ended;

    /// <summary>Starts the session.</summary>
    /// <remarks>
    /// The app has to be on the screen. A SmartAlarm needs the request's StartAt, and the other kinds start at once.
    /// </remarks>
    /// <param name="request">When a SmartAlarm starts, and what Wear OS shows.</param>
    /// <returns>A task that ends once the session runs, or the SmartAlarm is set.</returns>
    /// <exception cref="InvalidOperationException">The watch didn't start the session; the message says why.</exception>
    Task StartAsync(RuntimeSessionRequest? request = null);

    /// <summary>
    /// Ends the session, a ringing alarm, or cancels one that hasn't started. watchOS ends a SmartAlarm that has started only
    /// once the app is on the screen.
    /// </summary>
    void Stop();

    /// <summary>
    /// Rings a SmartAlarm that has started: taps the wrist again and again until Stop, or until the user stops it on the
    /// watch's own alarm screen, which appears when the app isn't on the screen.
    /// </summary>
    /// <remarks>Wear OS vibrates strongly whatever the haptic.</remarks>
    /// <param name="haptic">What an Apple Watch plays.</param>
    /// <param name="repeatEvery">The time between two taps, at most a minute. 2 seconds without a value.</param>
    void NotifyUser(HapticFeedback haptic = HapticFeedback.Notification, TimeSpan? repeatEvery = null);
}

/// <summary>What the app keeps running for. It decides how long watchOS lets it.</summary>
public enum RuntimeSessionKind
{
    /// <summary>A short exercise for the user's wellbeing, such as brushing teeth: 10 minutes on watchOS.</summary>
    SelfCare,

    /// <summary>A meditation: an hour on watchOS.</summary>
    Mindfulness,

    /// <summary>Stretching and strengthening: an hour on watchOS, also behind other apps.</summary>
    PhysicalTherapy,

    /// <summary>An alarm that finds a good moment to ring within 30 minutes.</summary>
    SmartAlarm,
}

/// <summary>Whether a session runs.</summary>
public enum RuntimeSessionState
{
    /// <summary>No session.</summary>
    None,

    /// <summary>A SmartAlarm waits for its StartAt.</summary>
    Scheduled,

    /// <summary>The session runs. A SmartAlarm has started.</summary>
    Running,
}

/// <summary>What a session needs to start.</summary>
public sealed record RuntimeSessionRequest
{
    /// <summary>When a SmartAlarm starts, also when the app is closed then. watchOS takes the next 36 hours only.</summary>
    public DateTimeOffset? StartAt { get; init; }

    /// <summary>
    /// Shown by Wear OS under the app's name, on the watch face and when the alarm rings. watchOS has its own texts.
    /// </summary>
    public string? Text { get; init; }

    /// <summary>
    /// The page that a ringing SmartAlarm opens. Wear OS also opens it when the user taps the ongoing activity.
    /// </summary>
    public string? Route { get; init; }
}

/// <summary>Why a session ended.</summary>
public enum RuntimeSessionEndReason
{
    /// <summary>The app or the user ended it.</summary>
    Stopped,

    /// <summary>Its time was up.</summary>
    Expired,

    /// <summary>The user left the app, which ends SelfCare and Mindfulness on watchOS.</summary>
    LeftApp,

    /// <summary>The watch needed the battery or the processor for something else.</summary>
    System,

    /// <summary>It couldn't start or go on.</summary>
    /// <remarks>
    /// Also a SmartAlarm that watchOS forgot, as it does when the app is updated: set it again if it is still wanted.
    /// </remarks>
    Failed,
}

/// <summary>What IRuntimeSession.Ended tells.</summary>
/// <param name="reason">Why the session ended.</param>
public sealed class RuntimeSessionEndedEventArgs(RuntimeSessionEndReason reason) : EventArgs
{
    /// <summary>Why the session ended.</summary>
    public RuntimeSessionEndReason Reason { get; } = reason;
}

/// <summary>Runs when a SmartAlarm starts, also when that starts the app.</summary>
/// <remarks>
/// <code>
/// builder.Services.AddSingleton&lt;IRuntimeSessionHandler, WakeUp&gt;();
/// </code>
/// The app then has 30 minutes to find a good moment for NotifyUser, such as when the user moves. Without a handler, or when it
/// throws, the alarm rings at once. Called on a thread pool thread.
/// </remarks>
public interface IRuntimeSessionHandler
{
    /// <summary>The SmartAlarm has started.</summary>
    /// <param name="session">Rings the alarm with NotifyUser.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnStartedAsync(IRuntimeSession session);
}
