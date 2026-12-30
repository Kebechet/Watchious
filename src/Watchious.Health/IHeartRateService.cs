using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

/// <summary>The heart rate without a workout, for a page that shows it.</summary>
/// <remarks>
/// <code>
/// Health.HeartRate.HeartRateReceived += OnHeartRate;
/// await Health.HeartRate.Start();
/// </code>
/// Wear OS measures it live, about once a second. ⚠️ An Apple Watch doesn't let an app do that: it gives the last one that the
/// watch recorded, and each new one, every few minutes. Live ones come there only while a workout of the app runs
/// (WorkoutOptions.SaveInHealth).
/// </remarks>
public interface IHeartRateService
{
    /// <summary>
    /// Whether the service is on: from Start until Stop, also while the app isn't on the screen and so gets none.
    /// </summary>
    bool IsMonitoring { get; }

    /// <summary>Turns the heart rate on.</summary>
    /// <remarks>The watch measures while the app is on the screen, and goes on when the user comes back to it.</remarks>
    /// <returns>A task that ends once the watch measures.</returns>
    /// <exception cref="Essentials.PermissionException">
    /// The user hasn't allowed the heart rate (IHealthService.RequestPermissions with HealthDataType.HeartRate; an Apple Watch
    /// tells only that the user wasn't asked).
    /// </exception>
    /// <exception cref="Essentials.FeatureNotSupportedException">The watch has none.</exception>
    /// <exception cref="InvalidOperationException">It is already monitoring.</exception>
    Task Start();

    /// <summary>Turns it off again. The sensor takes battery, so a page stops it in its Dispose.</summary>
    /// <returns>A task that ends once the sensor is off.</returns>
    Task Stop();

    /// <summary>A new heart rate. Raised on any thread. Subscribers unsubscribe when they are disposed.</summary>
    event EventHandler<HeartRateReading>? HeartRateReceived;
}

/// <summary>A heart rate from IHeartRateService.</summary>
/// <param name="HeartRate">The heart rate, and when it was measured (Timestamp).</param>
/// <param name="IsLive">
/// The watch measured it just now, for this app. Otherwise it is one that the watch recorded on its own.
/// </param>
public sealed record HeartRateReading(HeartRateSample HeartRate, bool IsLive);

/// <summary>
/// The heart rates that the watch measures through the day, also when the watch started the app only for them.
/// </summary>
/// <remarks>
/// <code>
/// builder.Services.AddHeartRateHandler&lt;HeartRateLog&gt;();
/// </code>
/// The project sets WatchiousHealthInBackground, and the app asks the user with RequestPermissions and
/// canRequestBackgroundReadPermission. It gets the app's services through its constructor and runs without a page, on a thread
/// pool thread. It has a few seconds.
/// </remarks>
public interface IHeartRateHandler
{
    /// <summary>The watch has new heart rates.</summary>
    /// <remarks>
    /// Many at once: Wear OS collects them while the watch sleeps, and an Apple Watch gives them at most once an hour.
    /// </remarks>
    /// <param name="heartRates">The heart rates, the oldest first.</param>
    /// <param name="cancellationToken">The watch wants the app to stop.</param>
    /// <returns>A task that ends with the app's work.</returns>
    Task OnHeartRatesReceivedAsync(IReadOnlyList<HeartRateSample> heartRates, CancellationToken cancellationToken);
}
