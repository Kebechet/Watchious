using System.Globalization;
using Microsoft.Extensions.Localization;
using Watchious.Controls;
using Watchious.Essentials;
using Watchious.Glance;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>A Tile on Wear OS, and a card in the Smart Stack of an Apple Watch: the taps, and during a break what is left of it.</summary>
public sealed class TodayCard(IPreferences preferences, IStringLocalizer<Strings> texts, TimeProvider time) : IGlanceCardProvider
{
    public const string Id = "today";

    public Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
    {
        var count = TapsComplication.Load(preferences);
        var taps = new GlanceCard(texts["Taps"].Value)
        {
            Icon = Icon.Plus,
            Value = count,
            Through = TapsComplication.Goal,
            ValueText = count.ToString(CultureInfo.CurrentCulture),
            Body = texts["OfGoal", TapsComplication.Goal].Value,
            Buttons =
            [
                new GlanceButton(texts["Summary"], Routes.Summary(count: count)) { Icon = Icon.List },
                new GlanceButton(texts["Break"], Routes.Break()) { Icon = Icon.Timer },
            ],
            Description = texts["TapsOfGoal", count, TapsComplication.Goal],
            Route = "/",
        };
        var end = BreakComplication.Load(preferences);
        IReadOnlyList<GlanceCard> cards = end is null || end <= time.GetUtcNow()
            ? [taps]
            :
            [
                new GlanceCard(texts["Break"].Value)
                {
                    Icon = Icon.Timer,
                    Body = GlanceText.Countdown(end.Value, texts["BreakEndsIn"]),
                    Buttons = [new GlanceButton(texts["Taps"], "/") { Icon = Icon.Plus }],
                    Route = Routes.Break(),
                },
                // The watch goes on to it by itself.
                taps with { Start = end },
            ];
        return Task.FromResult(cards);
    }
}
