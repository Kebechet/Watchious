using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.InAppBilling;

// What is the same with both stores.
internal sealed class InAppBillingService : IInAppBilling, IDisposable
{
    private readonly IStore _store;
    private readonly IAppLifecycle _lifecycle;
    private readonly WatchEvents _events;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();
    private (Product Product, Task<PurchaseResult> Result)? _sale;
    // What the app read last. Null before.
    private IReadOnlyList<Purchase>? _known;

    public InAppBillingService(IStore store, IAppLifecycle lifecycle, WatchEvents events, ILogger<InAppBillingService> logger)
    {
        _store = store;
        _lifecycle = lifecycle;
        _events = events;
        _logger = logger;
        store.Start(OnPurchasesChanged);
        lifecycle.StateChanged += OnStateChanged;
    }

    public event EventHandler? PurchasesChanged;

    public void Dispose()
    {
        _lifecycle.StateChanged -= OnStateChanged;
        (_store as IDisposable)?.Dispose();
    }

    public Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken = default)
    {
        return _store.CanMakePaymentsAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<Product>> GetProductsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(ids);
        var wanted = ids.Distinct().ToList();
        if (wanted.Count == 0)
        {
            return [];
        }

        var products = await _store.GetProductsAsync(wanted, cancellationToken);
        var missing = wanted.Where(id => products.All(product => product.Id != id)).ToList();
        if (missing.Count > 0)
        {
            _logger.LogInformation("The store has no product with the id {Ids}.", string.Join(", ", missing));
        }

        return products.OrderBy(product => wanted.IndexOf(product.Id)).ToList();
    }

    public Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions? options = null)
    {
        ArgumentNullException.ThrowIfNull(product);
        lock (_lock)
        {
            if (_sale is not null && !_sale.Value.Result.IsCompleted)
            {
                // A second tap on the same button.
                return _sale.Value.Product.IsSameAs(product)
                    ? _sale.Value.Result
                    : throw new InvalidOperationException($"The store's screen for {_sale.Value.Product.Id} is still open.");
            }

            var result = SellAsync(product, options ?? new PurchaseOptions());
            _sale = (product, result);
            return result;
        }
    }

    public async Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken = default)
    {
        var purchases = await _store.GetPurchasesAsync(cancellationToken);
        _known = purchases;
        return purchases;
    }

    public async Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken = default)
    {
        var purchases = await _store.RestorePurchasesAsync(cancellationToken);
        _known = purchases;
        return purchases;
    }

    public async Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(purchase);
        await _store.ConsumeAsync(purchase, cancellationToken);
        _known = _known?.Where(other => other.OrderId != purchase.OrderId || other.ProductId != purchase.ProductId).ToList();
    }

    private async Task<PurchaseResult> SellAsync(Product product, PurchaseOptions options)
    {
        // Out of the lock, and off the page's thread.
        await Task.Yield();
        var result = await _store.PurchaseAsync(product, options);
        if (result.Status == PurchaseStatus.Purchased)
        {
            OnPurchasesChanged();
        }

        return result;
    }

    private void OnPurchasesChanged()
    {
        _events.Raise(PurchasesChanged, this);
    }

    // Google Play doesn't tell of a refund or of a purchase on another device, so the app looks when the user comes back to it.
    private void OnStateChanged(object? sender, AppStateChangedEventArgs args)
    {
        if (args.State == AppState.Active && _known is not null && PurchasesChanged is not null)
        {
            _ = LookAgainAsync(_known);
        }
    }

    // Apple signs the same transaction anew each time.
    private static Purchase WithoutToken(Purchase purchase)
    {
        return purchase with { Token = "" };
    }

    private async Task LookAgainAsync(IReadOnlyList<Purchase> known)
    {
        try
        {
            var purchases = await _store.GetPurchasesAsync(CancellationToken.None);
            if (known.Select(WithoutToken).ToHashSet().SetEquals(purchases.Select(WithoutToken)))
            {
                return;
            }

            _known = purchases;
            OnPurchasesChanged();
        }
        catch (InAppBillingException exception)
        {
            _logger.LogDebug("The purchases can't be read now: {Reason}", exception.Message);
        }
    }
}
