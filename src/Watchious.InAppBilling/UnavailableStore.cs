using Watchious.Essentials;

namespace Watchious.InAppBilling;

// Without a watch, not even a simulated one.
internal sealed class UnavailableStore : IStore
{
    public void Start(Action onPurchasesChanged)
    {
    }

    public Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(false);
    }

    public Task<IReadOnlyList<Product>> GetProductsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        return Task.FromException<IReadOnlyList<Product>>(NotSupported());
    }

    public Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions options)
    {
        return Task.FromException<PurchaseResult>(NotSupported());
    }

    public Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken)
    {
        return Task.FromException<IReadOnlyList<Purchase>>(NotSupported());
    }

    public Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken)
    {
        return Task.FromException<IReadOnlyList<Purchase>>(NotSupported());
    }

    public Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken)
    {
        return Task.FromException(NotSupported());
    }

    private static FeatureNotSupportedException NotSupported()
    {
        return new FeatureNotSupportedException("Only a watch, the preview and live mode have a store.");
    }
}
