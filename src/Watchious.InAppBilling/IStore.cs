namespace Watchious.InAppBilling;

// The store of one platform. Every call may come on any thread.
internal interface IStore
{
    // Tells of what happens outside of a call, from then on.
    void Start(Action onPurchasesChanged);

    Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken);

    // In any order. Unknown ids are left out.
    Task<IReadOnlyList<Product>> GetProductsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken);

    Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions options);

    Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken);

    Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken);
}
