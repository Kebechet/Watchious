using Watchious.Essentials;

namespace Watchious.InAppBilling;

// The store of the preview, live mode and an app's tests: it sells what the app gave AddInAppBilling, asks in a dialog, and forgets
// everything with the app.
internal sealed class SimulatedStore(ISimulatedWatch watch, IReadOnlyList<Product> products) : IStore
{
    private readonly Lock _lock = new();
    private readonly List<Sale> _sales = [];
    private int _lastOrder;

    public void Start(Action onPurchasesChanged)
    {
    }

    public Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<Product>> GetProductsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        IReadOnlyList<Product> found = products.Where(product => ids.Contains(product.Id)).ToList();
        return Task.FromResult(found);
    }

    public async Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions options)
    {
        if (!products.Any(product.IsSameAs))
        {
            throw new InAppBillingException(InAppBillingError.ProductNotAvailable, $"The made-up store has no product {product.Id}.");
        }

        var owned = GetPurchases().FirstOrDefault(purchase => purchase.ProductId == product.Id);
        if (owned is not null && !product.IsSubscription)
        {
            return new PurchaseResult(PurchaseStatus.Purchased, owned);
        }

        var isBuying = await watch.ConfirmAsync($"Buy {product.Name}?", GetTerms(product), "Buy", "Cancel");
        return isBuying ? new PurchaseResult(PurchaseStatus.Purchased, Sell(product, options)) : new PurchaseResult(PurchaseStatus.Cancelled);
    }

    public Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(GetPurchases());
    }

    public Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(GetPurchases());
    }

    public Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            if (_sales.RemoveAll(sale => sale.Purchase.Token == purchase.Token) == 0)
            {
                throw new InAppBillingException(InAppBillingError.NotOwned, $"Nobody owns {purchase.ProductId} any more.");
            }
        }

        return Task.CompletedTask;
    }

    private static string GetTerms(Product product)
    {
        return product.Period is null ? product.FormattedPrice : $"{product.FormattedPrice}, renews until you cancel it";
    }

    private Purchase Sell(Product product, PurchaseOptions options)
    {
        lock (_lock)
        {
            _lastOrder++;
            // Such a store sells one subscription at a time, as a group in App Store Connect.
            _sales.RemoveAll(sale => sale.Product.Id == product.Id || sale.Purchase.Token == options.Replaces?.Token);
            var purchase = new Purchase
            {
                ProductId = product.Id,
                OrderId = $"made-up-{_lastOrder}",
                Token = $"made-up-token-{_lastOrder}",
                PurchasedAt = watch.Clock.GetUtcNow(),
                WillRenew = product.IsSubscription ? true : null,
                AccountToken = options.AccountToken,
            };
            _sales.Add(new Sale(product, purchase));
            return purchase;
        }
    }

    private IReadOnlyList<Purchase> GetPurchases()
    {
        lock (_lock)
        {
            return _sales.Select(ReadNow).ToList();
        }
    }

    // As the watch's own store: only an Apple Watch tells when a subscription renews.
    private Purchase ReadNow(Sale sale)
    {
        if (sale.Product.Period is null || !watch.IsAppleWatch)
        {
            return sale.Purchase;
        }

        var period = sale.Product.Period.Value;
        var start = sale.Purchase.PurchasedAt;
        var renewals = 0;
        while (period.AddTo(start, renewals + 1) <= watch.Clock.GetUtcNow())
        {
            renewals++;
        }

        return sale.Purchase with { PurchasedAt = period.AddTo(start, renewals), ExpiresAt = period.AddTo(start, renewals + 1) };
    }

    private sealed record Sale(Product Product, Purchase Purchase);
}
