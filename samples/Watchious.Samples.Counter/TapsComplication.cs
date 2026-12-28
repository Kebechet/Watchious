using System.Globalization;
using Microsoft.Extensions.Localization;
using Watchious.Controls;
using Watchious.Glance;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>The taps on the first page's button, toward a goal, on a watch face. Its names are in the app's project.</summary>
public sealed class TapsComplication(Taps taps, IStringLocalizer<Strings> texts) : IComplicationProvider
{
    public const string Id = "taps";

    public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var count = taps.Count;
        IReadOnlyList<ComplicationEntry> entries =
        [
            new(count.ToString(CultureInfo.CurrentCulture))
            {
                Title = texts["Taps"].Value,
                LongText = texts["TapsOfGoal", count, Taps.Goal].Value,
                Description = texts["TapsOfGoal", count, Taps.Goal],
                Icon = Icon.Plus,
                Value = count,
                Through = Taps.Goal,
                Route = Routes.Summary(count: count),
            },
        ];
        return Task.FromResult(entries);
    }
}
