using Watchious.InAppBilling;

namespace Watchious.Core.Tests;

// The store of a watch in the tests.
internal sealed class FakeStore : IStore, IDisposable
{
    private Action? _onPurchasesChanged;

    public List<Product> Products { get; } = [];

    public List<Purchase> Purchases { get; set; } = [];

    public List<IReadOnlyList<string>> AskedIds { get; } = [];

    public List<(Product Product, PurchaseOptions Options)> Sales { get; } = [];

    public Func<Product, Task<PurchaseResult>> Sell { get; set; } = _ => Task.FromResult(new PurchaseResult(PurchaseStatus.Cancelled));

    public InAppBillingException? Failure { get; set; }

    public int Reads { get; private set; }

    public bool IsDisposed { get; private set; }

    public static Purchase CreatePurchase(string productId, string order = "1", string token = "token")
    {
        return new Purchase
        {
            ProductId = productId,
            OrderId = order,
            Token = token,
            PurchasedAt = new DateTimeOffset(2026, 3, 1, 10, 0, 0, TimeSpan.Zero),
        };
    }

    public static Product CreateProduct(string id, string? plan = null, BillingPeriod? period = null)
    {
        return new Product { Id = id, PlanId = plan, Name = id, Price = 1.99m, CurrencyCode = "EUR", FormattedPrice = "€1.99", Period = period };
    }

    public void Start(Action onPurchasesChanged)
    {
        _onPurchasesChanged = onPurchasesChanged;
    }

    public void Dispose()
    {
        IsDisposed = true;
    }

    public void ChangePurchases()
    {
        _onPurchasesChanged?.Invoke();
    }

    public Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken)
    {
        return Task.FromResult(true);
    }

    public Task<IReadOnlyList<Product>> GetProductsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        AskedIds.Add(ids);
        IReadOnlyList<Product> found = Products.Where(product => ids.Contains(product.Id)).ToList();
        return Failure is null ? Task.FromResult(found) : Task.FromException<IReadOnlyList<Product>>(Failure);
    }

    public Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions options)
    {
        Sales.Add((product, options));
        return Failure is null ? Sell(product) : Task.FromException<PurchaseResult>(Failure);
    }

    public Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken)
    {
        Reads++;
        IReadOnlyList<Purchase> purchases = [.. Purchases];
        return Failure is null ? Task.FromResult(purchases) : Task.FromException<IReadOnlyList<Purchase>>(Failure);
    }

    public Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken)
    {
        return GetPurchasesAsync(cancellationToken);
    }

    public Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken)
    {
        Purchases.RemoveAll(other => other.OrderId == purchase.OrderId);
        return Task.CompletedTask;
    }
}
