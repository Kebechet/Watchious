using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.InAppBilling;

// WatchiousStoreAnswer in Swift.
internal sealed record AppleStoreAnswer
{
    public AppleProduct[]? Products { get; init; }

    public ApplePurchase[]? Purchases { get; init; }

    public PurchaseStatus Status { get; init; }

    public InAppBillingError? Error { get; init; }

    public string? Message { get; init; }

    public static AppleStoreAnswer Read(string json)
    {
        var answer = JsonSerializer.Deserialize(json, AppleStoreJsonContext.Default.AppleStoreAnswer)
            ?? throw new JsonException("The watch's answer is empty.");
        return answer.Error is null
            ? answer
            : throw new InAppBillingException(answer.Error.Value, $"StoreKit answered: {answer.Message}");
    }

    public IReadOnlyList<Product> GetProducts()
    {
        return (Products ?? []).Select(product => product.ToProduct()).ToList();
    }

    public IReadOnlyList<Purchase> GetPurchases()
    {
        return (Purchases ?? []).Select(purchase => purchase.ToPurchase()).ToList();
    }
}

internal sealed record AppleProduct(
    string Id,
    string Name,
    string Description,
    string Price,
    string CurrencyCode,
    string FormattedPrice,
    AppleProduct.AppleOffer? IntroductoryOffer,
    BillingPeriod? Period)
{
    public Product ToProduct()
    {
        return new Product
        {
            Id = Id,
            Name = Name,
            Description = Description,
            Price = ReadPrice(Price),
            CurrencyCode = CurrencyCode,
            FormattedPrice = FormattedPrice,
            Period = Period,
            IntroductoryPrices = IntroductoryOffer is null
                ? []
                : [new IntroductoryPrice(ReadPrice(IntroductoryOffer.Price), IntroductoryOffer.FormattedPrice, IntroductoryOffer.Period, IntroductoryOffer.Count)],
        };
    }

    private static decimal ReadPrice(string price)
    {
        return decimal.Parse(price, CultureInfo.InvariantCulture);
    }

    public sealed record AppleOffer(string Price, string FormattedPrice, BillingPeriod Period, int Count);
}

// The times are seconds since 1970.
internal sealed record ApplePurchase(
    string ProductId,
    string Transaction,
    string Token,
    double PurchasedAt,
    double? ExpiresAt,
    bool? WillRenew,
    int Quantity,
    Guid? Account)
{
    public Purchase ToPurchase()
    {
        return new Purchase
        {
            ProductId = ProductId,
            OrderId = Transaction,
            Token = Token,
            PurchasedAt = DateTimeOffset.UnixEpoch.AddSeconds(PurchasedAt),
            ExpiresAt = ExpiresAt is null ? null : DateTimeOffset.UnixEpoch.AddSeconds(ExpiresAt.Value),
            WillRenew = WillRenew,
            Quantity = Quantity,
            AccountToken = Account,
        };
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppleStoreAnswer))]
[JsonSerializable(typeof(string[]))]
internal sealed partial class AppleStoreJsonContext : JsonSerializerContext;
