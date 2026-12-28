using System.Globalization;
using Microsoft.Extensions.Localization;
using Watchious.Controls;
using Watchious.Glance;
using Watchious.Samples.Counter.Resources;

namespace Watchious.Samples.Counter;

/// <summary>A Tile on Wear OS, and a card in the Smart Stack of an Apple Watch: the taps, and during a break what is left of it.</summary>
public sealed class TodayCard(Taps taps, Breaks breaks, IStringLocalizer<Strings> texts, TimeProvider time) : IGlanceCardProvider
{
    public const string Id = "today";

    public Task<IReadOnlyList<GlanceCard>> GetCardsAsync(CancellationToken cancellationToken)
    {
        var count = taps.Count;
        var tapsCard = new GlanceCard(texts["Taps"].Value)
        {
            Icon = Icon.Plus,
            Value = count,
            Through = Taps.Goal,
            ValueText = count.ToString(CultureInfo.CurrentCulture),
            Body = texts["OfGoal", Taps.Goal].Value,
            Buttons =
            [
                new GlanceButton(texts["Summary"], Routes.Summary(count: count)) { Icon = Icon.List },
                new GlanceButton(texts["Break"], Routes.Break()) { Icon = Icon.Timer },
            ],
            Description = texts["TapsOfGoal", count, Taps.Goal],
            Route = "/",
        };
        var end = breaks.End;
        IReadOnlyList<GlanceCard> cards = end is null || end <= time.GetUtcNow()
            ? [tapsCard]
            :
            [
                new GlanceCard(texts["Break"].Value)
                {
                    Icon = Icon.Timer,
                    Body = GlanceText.Countdown(end.Value, texts["BreakEndsIn"]),
                    Buttons = [new GlanceButton(texts["Taps"], "/") { Icon = Icon.Plus }],
                    Route = Routes.Break(),
                    RelevantWhen = [GlanceRelevance.Between(time.GetUtcNow(), end.Value, GlancePriority.High)],
                },
                // The watch goes on to it by itself.
                tapsCard with { Start = end },
            ];
        return Task.FromResult(cards);
    }
}
