using System.Globalization;
using Microsoft.Extensions.Localization;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>The taps on the first page's button, toward a goal, on a watch face. Its names are in the app's project.</summary>
public sealed class TapsComplication(IPreferences preferences, IStringLocalizer<Strings> texts) : IComplicationProvider
{
    public const string Id = "taps";
    public const int Goal = 20;
    private const string CountKey = "taps";

    public static int Load(IPreferences preferences)
    {
        return preferences.Get(CountKey, 0);
    }

    public static int Load(IPreferences preferences)
    {
        return preferences.Get(CountKey, 0);
    }

    public static void Save(IPreferences preferences, int count)
    {
        preferences.Set(CountKey, count);
    }

    public Task<IReadOnlyList<ComplicationEntry>> GetEntriesAsync(CancellationToken cancellationToken)
    {
        var count = Load(preferences);
        IReadOnlyList<ComplicationEntry> entries =
        [
            new(count.ToString(CultureInfo.CurrentCulture))
            {
                Title = texts["Taps"].Value,
                LongText = texts["TapsOfGoal", count, Goal].Value,
                Description = texts["TapsOfGoal", count, Goal],
                Icon = Icon.Plus,
                Value = count,
                Through = Goal,
                Route = Routes.Summary(count: count),
            },
        ];
        return Task.FromResult(entries);
    }
}
