using Kebechet.Types.Health.Models.Metrics;

namespace Watchious.Health;

// The heart rate without a workout, for a page that shows it:
//     Health.HeartRate.HeartRateReceived += OnHeartRate;
//     await Health.HeartRate.Start();
// Wear OS measures it live, about once a second. ⚠️ An Apple Watch doesn't let an app do that: it gives the last one that the watch
// recorded, and each new one, every few minutes. Live ones come there only while a workout of the app runs
// (WorkoutOptions.SaveInHealth).
public interface IHeartRateService
{
    // From Start until Stop, also while the app isn't on the screen and so gets none.
    bool IsMonitoring { get; }

    // The watch measures while the app is on the screen, and goes on when the user comes back to it. Throws PermissionException
    // when the user hasn't allowed the heart rate (IHealthService.RequestPermissions with HealthDataType.HeartRate; an Apple Watch
    // tells only that the user wasn't asked), FeatureNotSupportedException on a watch without one, and InvalidOperationException
    // when it is already monitoring.
    Task Start();

    // The sensor takes battery, so a page stops it in its Dispose.
    Task Stop();

    // Raised on any thread. Subscribers unsubscribe when they are disposed.
    event EventHandler<HeartRateReading>? HeartRateReceived;
}

// IsLive: the watch measured it just now, for this app. Otherwise it is one that the watch recorded on its own, and
// HeartRate.Timestamp tells when.
public sealed record HeartRateReading(HeartRateDto HeartRate, bool IsLive);

// The heart rates that the watch measures through the day, also when the watch started the app only for them:
//     builder.Services.AddHeartRateHandler<HeartRateLog>();
// The project sets WatchiousHealthInBackground, and the app asks the user with RequestPermissions and
// canRequestBackgroundReadPermission. It gets the app's services through its constructor and runs without a page, on a thread pool
// thread. It has a few seconds.
public interface IHeartRateHandler
{
    // Many at once, the oldest first: Wear OS collects them while the watch sleeps, and an Apple Watch gives them at most once an
    // hour.
    Task OnHeartRatesReceivedAsync(IReadOnlyList<HeartRateDto> heartRates, CancellationToken cancellationToken);
}
