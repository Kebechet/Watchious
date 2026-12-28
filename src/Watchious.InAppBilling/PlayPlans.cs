using System.Globalization;

namespace Watchious.InAppBilling;

// One price of an offer in Google Play. Period is a duration of ISO 8601, such as "P1M".
internal sealed record PlayPhase(string FormattedPrice, long Micros, string CurrencyCode, string Period, int Cycles)
{
    public decimal Price => Micros / 1_000_000m;
}

// A way to buy a subscription in Google Play: a base plan, or an offer for one with its first prices. The last phase is the plan's own.
internal sealed record PlayOffer(string PlanId, string? OfferId, IReadOnlyList<string> Tags, string Token, IReadOnlyList<PlayPhase> Phases);

// What Watchious makes of the base plans and offers of Google Play. Apart from the library's own classes, so that the tests can use it.
internal static class PlayPlans
{
    private const double DaysOfMonth = 365.25 / 12;

    public static IEnumerable<Product> ToProducts(string id, string name, string description, IReadOnlyList<PlayOffer> offers)
    {
        foreach (var planId in offers.Select(offer => offer.PlanId).Distinct())
        {
            var offer = Choose(offers, planId);
            var price = offer.Phases[^1];
            yield return new Product
            {
                Id = id,
                PlanId = planId,
                Name = name,
                Description = description,
                Price = price.Price,
                CurrencyCode = price.CurrencyCode,
                FormattedPrice = price.FormattedPrice,
                Period = ReadPeriod(price.Period),
                IntroductoryPrices = offer.Phases.SkipLast(1).Select(ToIntroductoryPrice).ToList(),
            };
        }
    }

    // Google returns the offers that the user can have. As on an Apple Watch, the user gets the best of them: the longest free trial, or
    // else the lowest first price. One with a tag of its own is for the app's own rules, which nobody knows here. An offer has the tags of
    // its base plan too.
    public static PlayOffer Choose(IReadOnlyList<PlayOffer> offers, string? planId)
    {
        var plan = offers.Where(offer => offer.PlanId == planId).ToList();
        var planTags = plan.FirstOrDefault(offer => offer.OfferId is null)?.Tags ?? [];
        return plan
            .Where(offer => offer.Tags.All(planTags.Contains))
            .OrderBy(offer => offer.OfferId is null)
            .ThenByDescending(GetFreeDays)
            .ThenBy(offer => offer.Phases[0].Micros)
            .First();
    }

    public static BillingPeriod ReadPeriod(string text)
    {
        var parts = new Dictionary<char, int>();
        var digits = "";
        foreach (var letter in text.AsSpan(1))
        {
            if (char.IsAsciiDigit(letter))
            {
                digits += letter;
                continue;
            }

            parts[letter] = int.Parse(digits, CultureInfo.InvariantCulture);
            digits = "";
        }

        var months = (12 * parts.GetValueOrDefault('Y')) + parts.GetValueOrDefault('M');
        var weeks = parts.GetValueOrDefault('W');
        var days = parts.GetValueOrDefault('D');
        if (months > 0)
        {
            return months % 12 == 0 ? new BillingPeriod(months / 12, BillingPeriodUnit.Year) : new BillingPeriod(months, BillingPeriodUnit.Month);
        }

        return days == 0 ? new BillingPeriod(weeks, BillingPeriodUnit.Week) : new BillingPeriod((7 * weeks) + days, BillingPeriodUnit.Day);
    }

    private static double GetFreeDays(PlayOffer offer)
    {
        return offer.Phases.Where(phase => phase.Micros == 0).Sum(phase =>
        {
            var period = ReadPeriod(phase.Period);
            return phase.Cycles * period.Count * period.Unit switch
            {
                BillingPeriodUnit.Day => 1,
                BillingPeriodUnit.Week => 7,
                BillingPeriodUnit.Month => DaysOfMonth,
                _ => 12 * DaysOfMonth,
            };
        });
    }

    private static IntroductoryPrice ToIntroductoryPrice(PlayPhase phase)
    {
        return new IntroductoryPrice(phase.Price, phase.FormattedPrice, ReadPeriod(phase.Period), phase.Cycles);
    }
}
