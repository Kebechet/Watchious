namespace Watchious.InAppBilling;

/// <summary>How the store's screen ended.</summary>
/// <param name="Status">Whether the user bought the product.</param>
/// <param name="Purchase">The purchase, for Purchased only.</param>
public sealed record PurchaseResult(PurchaseStatus Status, Purchase? Purchase = null);

/// <summary>Whether the user bought a product.</summary>
public enum PurchaseStatus
{
    /// <summary>The user owns it, also when that was so before.</summary>
    Purchased,

    /// <summary>The user closed the store's screen.</summary>
    Cancelled,

    /// <summary>
    /// The user hasn't paid yet, such as a child whose parents have to approve it. PurchasesChanged tells when it is there. Don't give the
    /// user anything until then.
    /// </summary>
    Pending,
}
