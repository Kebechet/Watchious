namespace Watchious.Health;

/// <summary>What the user did today, from midnight until now, for a page or a complication with a daily goal.</summary>
/// <remarks>
/// <code>
/// await Health.Today.RequestPermission([DailyTotal.Steps]);
/// Health.Today.TotalsReceived += OnTotals;
/// await Health.Today.Start([DailyTotal.Steps]);
/// </code>
/// The watch counts them itself, also while the app isn't open. An Apple Watch has an iPhone's part in them too.
/// </remarks>
public interface IDailyTotalsService
{
    /// <summary>Whether the service is on: from Start until Stop, also while the app isn't on the screen and so gets none.</summary>
    bool IsMonitoring { get; }

    /// <summary>What this watch counts. Wear OS watches differ, such as one without a barometer, which counts no floors.</summary>
    /// <returns>The totals. None on a device without health data.</returns>
    Task<IReadOnlyCollection<DailyTotal>> GetSupported();

    /// <summary>Asks the user to allow these totals.</summary>
    /// <param name="totals">What the app shows. An Apple Watch asks for each, and Wear OS for all at once.</param>
    /// <param name="cancellationToken">Stops waiting for the answer.</param>
    /// <returns>
    /// Whether the user allows it. ⚠️ An Apple Watch never tells: true there, and the totals are null when the user refused.
    /// </returns>
    Task<bool> RequestPermission(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken = default);

    /// <summary>The totals of now, for code that needs them once, such as a complication's.</summary>
    /// <param name="totals">Which ones. The others are null.</param>
    /// <returns>The totals. One that the watch doesn't count, or hasn't told within a few seconds, is null.</returns>
    /// <exception cref="Essentials.PermissionException">
    /// The user hasn't allowed them (RequestPermission; an Apple Watch tells only that the user wasn't asked).
    /// </exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">The watch counts none of them.</exception>
    Task<DailyTotals> Get(IReadOnlyCollection<DailyTotal> totals);

    /// <summary>Turns TotalsReceived on.</summary>
    /// <remarks>It pauses while the app isn't on the screen, and starts with the totals of then when the user comes back.</remarks>
    /// <param name="totals">Which ones. The others are null.</param>
    /// <returns>A task that ends once the watch tells them.</returns>
    /// <exception cref="Essentials.PermissionException">As for Get.</exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">The watch counts none of them.</exception>
    /// <exception cref="InvalidOperationException">It is already monitoring.</exception>
    Task Start(IReadOnlyCollection<DailyTotal> totals);

    /// <summary>Turns it off again, as a page does in its Dispose.</summary>
    /// <returns>A task that ends once it is off.</returns>
    Task Stop();

    /// <summary>
    /// The totals of now, first soon after Start and then when one changes. The watch tells one after the other, so those that it
    /// hasn't told yet are null. ⚠️ An Apple Watch tells new ones only when it saves them in Health, not at each step. Raised on
    /// any thread. Subscribers unsubscribe when they are disposed.
    /// </summary>
    event EventHandler<DailyTotals>? TotalsReceived;
}

/// <summary>Something that a watch counts from midnight on.</summary>
public enum DailyTotal
{
    /// <summary>The steps.</summary>
    Steps = 0,

    /// <summary>The way on foot, in meters.</summary>
    Distance = 1,

    /// <summary>The floors that the user climbed.</summary>
    FloorsClimbed = 2,

    /// <summary>
    /// The energy, in kilocalories. ⚠️ An Apple Watch counts what the user burned by moving, and Wear OS includes the basal
    /// rate, which the user burns without any activity too. So don't compare them with each other.
    /// </summary>
    EnergyBurned = 3,
}

/// <summary>What the user did on a day until now. A value is null when the app didn't ask for it, or the watch has none.</summary>
public sealed record DailyTotals
{
    /// <summary>The day. After midnight the totals of the new day come with its date.</summary>
    public required DateOnly Day { get; init; }

    /// <summary>DailyTotal.Steps.</summary>
    public int? Steps { get; init; }

    /// <summary>DailyTotal.Distance, in meters.</summary>
    public double? Distance { get; init; }

    /// <summary>DailyTotal.FloorsClimbed.</summary>
    public int? FloorsClimbed { get; init; }

    /// <summary>DailyTotal.EnergyBurned, in kilocalories.</summary>
    public double? EnergyBurned { get; init; }
}
