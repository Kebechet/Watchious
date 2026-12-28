using Microsoft.Extensions.Localization;
using Watchious.Controls;
using Watchious.Glance;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>What is left of a break. The watch counts it down and goes on to the next entry without the app.</summary>
public sealed class BreakComplication(Breaks breaks, IStringLocalizer<Strings> texts, TimeProvider time) : IComplicationProvider
{
    public const string Id = "break";

    public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var end = breaks.End;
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
                    Text = GlanceText.Countdown(end.Value),
                    LongText = GlanceText.Countdown(end.Value, texts["BreakEndsIn"]),
                },
                over with { Start = end },
            ];
        return Task.FromResult(entries);
    }
}
