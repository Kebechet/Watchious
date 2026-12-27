using Microsoft.Extensions.Localization;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>What is left of a break. The watch counts it down and goes on to the next entry without the app.</summary>
public sealed class BreakComplication(IPreferences preferences, IStringLocalizer<Strings> texts, TimeProvider time) : IComplicationProvider
{
    public const string Id = "break";
    private const string EndKey = "break-end";

    public static DateTimeOffset? Load(IPreferences preferences)
    {
        var end = preferences.Get(EndKey, 0L);
        return end == 0 ? null : DateTimeOffset.FromUnixTimeMilliseconds(end);
    }

    public static void Save(IPreferences preferences, DateTimeOffset? end)
    {
        preferences.Set(EndKey, end?.ToUnixTimeMilliseconds() ?? 0);
    }

    public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var end = Load(preferences);
        var over = new ComplicationEntry("--")
        {
            Title = texts["Break"].Value,
            LongText = texts["NoBreak"].Value,
            Icon = Icon.Timer,
            Route = Routes.Break(),
        };
        IReadOnlyList<ComplicationEntry> entries = end is null || end <= time.GetUtcNow()
            ? [over]
            :
            [
                over with
                {
                    Text = ComplicationText.Countdown(end.Value),
                    LongText = ComplicationText.Countdown(end.Value, texts["BreakEndsIn"]),
                },
                over with { Start = end },
            ];
        return Task.FromResult(entries);
    }
}
