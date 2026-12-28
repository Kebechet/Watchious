namespace Watchious.InAppBilling;

/// <summary>Something that the app sells, with the store's own name and price for this user.</summary>
public sealed record Product
{
    /// <summary>The id in App Store Connect or the Play Console.</summary>
    public required string Id { get; init; }

    /// <summary>
    /// The base plan of a subscription on Wear OS, such as "monthly", which is a part of the product there. Null on an Apple Watch, where
    /// each plan is a product with an id of its own.
    /// </summary>
    public string? PlanId { get; init; }

    /// <summary>The name for the user.</summary>
    public required string Name { get; init; }

    /// <summary>What the store says about it.</summary>
    public string Description { get; init; } = "";

    /// <summary>The price in the currency of CurrencyCode. A subscription costs it once in each Period.</summary>
    public required decimal Price { get; init; }

    /// <summary>The currency as three letters, such as "EUR".</summary>
    public required string CurrencyCode { get; init; }

    /// <summary>The price as the store writes it, such as "4,99 €". This is the text to show.</summary>
    public required string FormattedPrice { get; init; }

    /// <summary>How long a subscription runs until it renews. Null for a one-time product.</summary>
    public BillingPeriod? Period { get; init; }

    /// <summary>Whether it renews by itself until the user cancels it.</summary>
    public bool IsSubscription => Period is not null;

    /// <summary>
    /// What this user pays first for the subscription, one after the other, such as nothing for a week. Empty without such an offer, or
    /// when the user has had it already. PurchaseAsync buys the subscription with it.
    /// </summary>
    public IReadOnlyList<IntroductoryPrice> IntroductoryPrices { get; init; } = [];

    // Reading the products again gives others, with new lists.
    internal bool IsSameAs(Product other)
    {
        return Id == other.Id && PlanId == other.PlanId;
    }
}

/// <summary>A price at the beginning of a subscription.</summary>
/// <param name="Price">The price of one Period. 0 for a free trial.</param>
/// <param name="FormattedPrice">The price as the store writes it.</param>
/// <param name="Period">How long the user has it for the price.</param>
/// <param name="Count">How many times the user pays it.</param>
public sealed record IntroductoryPrice(decimal Price, string FormattedPrice, BillingPeriod Period, int Count)
{
    /// <summary>Whether this is a free trial.</summary>
    public bool IsFree => Price == 0;
}

/// <summary>A time that a store sells, such as three months.</summary>
/// <param name="Count">How many of the Unit.</param>
/// <param name="Unit">Days, weeks, months or years.</param>
public readonly record struct BillingPeriod(int Count, BillingPeriodUnit Unit)
{
    // So many periods after the time. A month after 31 January is the end of February.
    internal DateTimeOffset AddTo(DateTimeOffset time, int times)
    {
        return Unit switch
        {
            BillingPeriodUnit.Day => time.AddDays(times * Count),
            BillingPeriodUnit.Week => time.AddDays(times * 7 * Count),
            BillingPeriodUnit.Month => time.AddMonths(times * Count),
            _ => time.AddYears(times * Count),
        };
    }
}

/// <summary>The unit of a BillingPeriod.</summary>
public enum BillingPeriodUnit
{
    /// <summary>Days.</summary>
    Day,

    /// <summary>Weeks.</summary>
    Week,

    /// <summary>Months of the calendar.</summary>
    Month,

    /// <summary>Years.</summary>
    Year,
}
