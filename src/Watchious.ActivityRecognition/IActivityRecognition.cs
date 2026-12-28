namespace Watchious.ActivityRecognition;

/// <summary>
/// What the user is doing right now, such as walking or cycling, as the watch tells it from its sensors: Core Motion on watchOS and
/// Google's Activity Recognition on Wear OS.
/// </summary>
/// <remarks>
/// <code>
/// Activities.ActivityChanged += OnActivity;
/// await Activities.StartAsync();
/// </code>
/// The watch needs some time until it is sure of a new activity. For a workout that the user starts, take
/// Kebechet.Watchious.Health instead, which measures it too.
/// </remarks>
public interface IActivityRecognition
{
    /// <summary>
    /// Whether this watch tells it. On Wear OS it needs Google Play services.
    /// </summary>
    bool IsSupported { get; }

    /// <summary>Whether ActivityChanged is on: from StartAsync until Stop.</summary>
    bool IsMonitoring { get; }

    /// <summary>Turns ActivityChanged on.</summary>
    /// <remarks>
    /// Asks for the permission on first use, Motion &amp; Fitness on watchOS and physical activity on Wear OS. The app says why it needs
    /// it in its project:
    /// <code>
    /// &lt;WatchiousUsageDescription Include="Motion" Text="Shows whether you walk or run." /&gt;
    /// </code>
    /// </remarks>
    /// <returns>A task that ends once the user has allowed it and the watch looks for activities.</returns>
    /// <exception cref="Essentials.PermissionException">The user doesn't allow it.</exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">IsSupported is false.</exception>
    /// <exception cref="InvalidOperationException">It is already monitoring.</exception>
    Task StartAsync();

    /// <summary>Turns it off again, as a page does in its Dispose. It costs battery on Wear OS while it is on.</summary>
    void Stop();

    /// <summary>
    /// The activity of now, first soon after StartAsync, and then when the user does something else or the watch is surer of it. Raised on
    /// any thread. While an Apple Watch has suspended the app none come, and the one of then comes when the app goes on.
    /// Subscribers unsubscribe when they are disposed.
    /// </summary>
    event EventHandler<RecognizedActivity>? ActivityChanged;
}

/// <summary>What the watch thinks that the user is doing.</summary>
/// <param name="Activity">What it is.</param>
/// <param name="Confidence">How sure the watch is.</param>
/// <param name="Since">When the watch noticed it.</param>
public sealed record RecognizedActivity(UserActivity Activity, ActivityConfidence Confidence, DateTimeOffset Since);

/// <summary>Something that a watch recognizes.</summary>
public enum UserActivity
{
    /// <summary>The user moves, but the watch can't tell how, or doesn't know yet.</summary>
    Unknown = 0,

    /// <summary>The user sits, stands or lies, or the watch lies on a table.</summary>
    Still = 1,

    /// <summary>On foot. Also when a Wear OS watch can't tell walking from running.</summary>
    Walking = 2,

    /// <summary>On foot, and faster.</summary>
    Running = 3,

    /// <summary>On a bicycle.</summary>
    Cycling = 4,

    /// <summary>In a car, a bus or a train. While it stands at a red light, a Wear OS watch may say Still instead.</summary>
    InVehicle = 5,
}

/// <summary>How sure the watch is of an activity.</summary>
public enum ActivityConfidence
{
    /// <summary>It may well be something else.</summary>
    Low = 0,

    /// <summary>It is probably right.</summary>
    Medium = 1,

    /// <summary>The watch is sure.</summary>
    High = 2,
}
