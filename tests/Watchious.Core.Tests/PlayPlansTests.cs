using Shouldly;
using Watchious.InAppBilling;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class PlayPlansTests
{
    [Theory]
    [InlineData("P1W", 1, BillingPeriodUnit.Week)]
    [InlineData("P4W", 4, BillingPeriodUnit.Week)]
    [InlineData("P3D", 3, BillingPeriodUnit.Day)]
    [InlineData("P2W3D", 17, BillingPeriodUnit.Day)]
    [InlineData("P1M", 1, BillingPeriodUnit.Month)]
    [InlineData("P6M", 6, BillingPeriodUnit.Month)]
    [InlineData("P12M", 1, BillingPeriodUnit.Year)]
    [InlineData("P1Y", 1, BillingPeriodUnit.Year)]
    [InlineData("P1Y6M", 18, BillingPeriodUnit.Month)]
    public void Period_IsRead(string text, int count, BillingPeriodUnit unit)
    {
        // Act
        var period = PlayPlans.ReadPeriod(text);

        // Assert
        period.ShouldBe(new BillingPeriod(count, unit));
    }

    [Fact]
    public void EachBasePlan_IsAProduct()
    {
        // Arrange
        PlayOffer[] offers =
        [
            CreateOffer("yearly", null, Phase(14_990_000, "P1Y")),
            CreateOffer("monthly", "first-month", Phase(0, "P1W"), Phase(990_000, "P1M", 2), Phase(1_990_000, "P1M")),
            CreateOffer("monthly", null, Phase(1_990_000, "P1M")),
        ];

        // Act
        var products = PlayPlans.ToProducts("plus", "Plus", "More of all", offers).ToList();

        // Assert
        products.Select(product => (product.Id, product.PlanId, product.Name, product.Description)).ShouldBe(
            [("plus", "yearly", "Plus", "More of all"), ("plus", "monthly", "Plus", "More of all")]);
        products.Select(product => (product.Price, product.CurrencyCode, product.FormattedPrice, product.Period)).ShouldBe(
        [
            (14.99m, "EUR", "14990000", new BillingPeriod(1, BillingPeriodUnit.Year)),
            (1.99m, "EUR", "1990000", new BillingPeriod(1, BillingPeriodUnit.Month)),
        ]);
        products[0].IntroductoryPrices.ShouldBeEmpty();
        products[1].IntroductoryPrices.ShouldBe(
        [
            new IntroductoryPrice(0, "0", new BillingPeriod(1, BillingPeriodUnit.Week), 1),
            new IntroductoryPrice(0.99m, "990000", new BillingPeriod(1, BillingPeriodUnit.Month), 2),
        ]);
    }

    [Fact]
    public void LongestFreeTrial_IsTheBestOffer()
    {
        // Arrange
        PlayOffer[] offers =
        [
            CreateOffer("monthly", null, Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "cheap", Phase(10_000, "P1M"), Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "week", Phase(0, "P1W"), Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "month", Phase(0, "P1M"), Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "weeks", Phase(0, "P1W", 5), Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "days", Phase(0, "P3D", 4), Phase(1_990_000, "P1M")),
        ];

        // Act
        var offer = PlayPlans.Choose(offers, "monthly");

        // Assert
        offer.OfferId.ShouldBe("weeks");
    }

    [Fact]
    public void WithoutAFreeTrial_TheLowestFirstPriceIsTheBestOffer()
    {
        // Arrange
        PlayOffer[] offers =
        [
            CreateOffer("monthly", null, Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "half", Phase(990_000, "P1M"), Phase(1_990_000, "P1M")),
            CreateOffer("monthly", "tenth", Phase(190_000, "P1M"), Phase(1_990_000, "P1M")),
            CreateOffer("yearly", "less", Phase(10_000, "P1M"), Phase(14_990_000, "P1Y")),
        ];

        // Act
        var offer = PlayPlans.Choose(offers, "monthly");

        // Assert
        offer.OfferId.ShouldBe("tenth");
    }

    [Fact]
    public void OfferWithATagOfItsOwn_IsLeftToTheApp()
    {
        // Arrange
        PlayOffer[] offers =
        [
            CreateOffer("monthly", null, Phase(1_990_000, "P1M")) with { Tags = ["all"] },
            CreateOffer("monthly", "win-back", Phase(0, "P1M"), Phase(1_990_000, "P1M")) with { Tags = ["all", "former-users"] },
            CreateOffer("monthly", "half", Phase(990_000, "P1M"), Phase(1_990_000, "P1M")) with { Tags = ["all"] },
        ];

        // Act
        var offer = PlayPlans.Choose(offers, "monthly");

        // Assert
        offer.OfferId.ShouldBe("half");
    }

    private static PlayOffer CreateOffer(string plan, string? offer, params PlayPhase[] phases)
    {
        return new PlayOffer(plan, offer, [], $"{plan}-{offer}", phases);
    }

    private static PlayPhase Phase(long micros, string period, int cycles = 1)
    {
        return new PlayPhase(micros.ToString(System.Globalization.CultureInfo.InvariantCulture), micros, "EUR", period, cycles);
    }
}
