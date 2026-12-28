using Shouldly;
using Watchious.InAppBilling;
using Xunit;

namespace Watchious.Core.Tests;

// What Swift sends (InAppBilling.swift) becomes the app's records.
public sealed class AppleStoreAnswerTests
{
    [Fact]
    public void Products_AreRead()
    {
        // Act
        var products = AppleStoreAnswer.Read(
            """
            {"products":[
              {"id":"plus.monthly","name":"Monthly","description":"More of all","price":"1.99","currencyCode":"EUR","formattedPrice":"1,99 €",
               "period":{"count":1,"unit":"Month"},
               "introductoryOffer":{"price":"0","formattedPrice":"0,00 €","period":{"count":3,"unit":"Day"},"count":1}},
              {"id":"coffee","name":"Coffee","description":"","price":"0.99","currencyCode":"EUR","formattedPrice":"0,99 €"}]}
            """).GetProducts();

        // Assert
        products.Count.ShouldBe(2);
        products[0].IntroductoryPrices.ShouldBe([new IntroductoryPrice(0, "0,00 €", new BillingPeriod(3, BillingPeriodUnit.Day), 1)]);
        (products[0] with { IntroductoryPrices = products[1].IntroductoryPrices }).ShouldBe(new Product
        {
            Id = "plus.monthly",
            Name = "Monthly",
            Description = "More of all",
            Price = 1.99m,
            CurrencyCode = "EUR",
            FormattedPrice = "1,99 €",
            Period = new BillingPeriod(1, BillingPeriodUnit.Month),
            IntroductoryPrices = products[1].IntroductoryPrices,
        });
        products[1].IsSubscription.ShouldBeFalse();
        products[1].IntroductoryPrices.ShouldBeEmpty();
    }

    [Fact]
    public void Purchase_IsRead()
    {
        // Act
        var answer = AppleStoreAnswer.Read(
            """
            {"status":"Purchased","purchases":[{"productId":"plus.monthly","transaction":"2000000123456789","token":"eyJ.a.b","purchasedAt":1767225600.5,
              "expiresAt":1769904000,"willRenew":false,"quantity":1,"account":"0E984725-C51C-4BF4-9960-E1C80E27ABA0"}]}
            """);

        // Assert
        answer.Status.ShouldBe(PurchaseStatus.Purchased);
        answer.GetPurchases().ShouldHaveSingleItem().ShouldBe(new Purchase
        {
            ProductId = "plus.monthly",
            OrderId = "2000000123456789",
            Token = "eyJ.a.b",
            PurchasedAt = new DateTimeOffset(2026, 1, 1, 0, 0, 0, 500, TimeSpan.Zero),
            ExpiresAt = new DateTimeOffset(2026, 2, 1, 0, 0, 0, TimeSpan.Zero),
            WillRenew = false,
            AccountToken = new Guid("0e984725-c51c-4bf4-9960-e1c80e27aba0"),
        });
    }

    [Theory]
    [InlineData("Cancelled", PurchaseStatus.Cancelled)]
    [InlineData("Pending", PurchaseStatus.Pending)]
    public void UnpaidPurchase_HasNone(string status, PurchaseStatus expected)
    {
        // Act
        var answer = AppleStoreAnswer.Read($$"""{"status":"{{status}}"}""");

        // Assert
        answer.Status.ShouldBe(expected);
        answer.GetPurchases().ShouldBeEmpty();
    }

    [Fact]
    public void Error_IsThrown()
    {
        // Act
        var exception = Should.Throw<InAppBillingException>(
            () => { AppleStoreAnswer.Read("""{"error":"PaymentsNotAllowed","message":"purchaseNotAllowed"}"""); });

        // Assert
        exception.Error.ShouldBe(InAppBillingError.PaymentsNotAllowed);
        exception.Message.ShouldBe("StoreKit answered: purchaseNotAllowed");
    }

    // The names travel as text, so a name that only one side has would fail on the watch.
    [Fact]
    public void NamesInSwift_AreThoseOfTheEnums()
    {
        // Arrange
        var swift = File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.InAppBilling", "watchOS", "InAppBilling.swift"));

        // Act
        var errors = Read(swift, "(?:name = |error: )\"([A-Za-z]+)\"");
        var statuses = Read(swift, "status: \"([A-Za-z]+)\"");
        var units = Read(swift, "unit = \"([A-Za-z]+)\"");

        // Assert
        errors.ShouldBe(Enum.GetNames<InAppBillingError>().Order(StringComparer.Ordinal));
        statuses.ShouldBe(Enum.GetNames<PurchaseStatus>().Order(StringComparer.Ordinal));
        units.ShouldBe(Enum.GetNames<BillingPeriodUnit>().Order(StringComparer.Ordinal));
    }

    private static List<string> Read(string text, string pattern)
    {
        return System.Text.RegularExpressions.Regex.Matches(text, pattern)
            .Select(match => match.Groups[1].Value).Distinct().Order(StringComparer.Ordinal).ToList();
    }
}
