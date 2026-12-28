namespace Watchious.InAppBilling;

/// <summary>Something that the user owns.</summary>
public sealed record Purchase
{
    /// <summary>The product's id, as Product.Id. On Wear OS the store doesn't tell the base plan of a subscription.</summary>
    public required string ProductId { get; init; }

    /// <summary>The store's number of the order, such as for a question to the support. Google gives none for a promotional code.</summary>
    public string? OrderId { get; init; }

    /// <summary>
    /// The proof for a server of the app's, which checks it with the store: the signed transaction (JWS) of Apple's, and the purchase
    /// token of Google's.
    /// </summary>
    public required string Token { get; init; }

    /// <summary>When the user bought it, or when the subscription was renewed last on an Apple Watch.</summary>
    public required DateTimeOffset PurchasedAt { get; init; }

    /// <summary>When the subscription ends or renews. Null for a one-time product, and on Wear OS, where Google tells it only to a server.</summary>
    public DateTimeOffset? ExpiresAt { get; init; }

    /// <summary>Whether the subscription renews. False once the user cancelled it, while it still runs. Null when the store doesn't know.</summary>
    public bool? WillRenew { get; init; }

    /// <summary>How many the user bought at once. Google Play lets the user choose it when the product allows it.</summary>
    public int Quantity { get; init; } = 1;

    /// <summary>The account that the app gave with PurchaseOptions.AccountToken.</summary>
    public Guid? AccountToken { get; init; }
}
