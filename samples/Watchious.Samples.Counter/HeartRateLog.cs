using System.Globalization;
using Kebechet.Types.Health.Models.Metrics;
using Watchious.Essentials;
using Watchious.Health;

namespace Watchious.Samples.Counter;

// What the watch measured through the day, for the heart rate page. The app's project has WatchiousHealthInBackground for it.
public sealed class HeartRateLog(IPreferences preferences) : IHeartRateHandler
{
    private const string Key = "background_heart_rates";
    private const string CountKey = "background_heart_rate_count";

    public static string GetLast(IPreferences preferences)
    {
        return preferences.Get(Key, "none yet")!;
    }

    public Task OnHeartRatesReceivedAsync(IReadOnlyList<HeartRateSample> heartRates, CancellationToken cancellationToken)
    {
        var count = preferences.Get(CountKey, 0) + heartRates.Count;
        var last = heartRates[^1];
        preferences.Set(CountKey, count);
        preferences.Set(Key, string.Create(
            CultureInfo.InvariantCulture,
            $"{last.BeatsPerMinute:F0} bpm at {last.Timestamp.ToLocalTime():HH:mm:ss}, {count} in all"));
        return Task.CompletedTask;
    }
}
