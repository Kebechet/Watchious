using System.Globalization;
using Android.App;
using Android.BillingClient.Api;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.InAppBilling.WearOS;

// Google Play through its Billing Library.
internal sealed class PlayStore : IStore, IDisposable
{
    private readonly IAppActivity _screen;
    private readonly ILogger _logger;
    private readonly BillingClient _client;
    private readonly Lock _lock = new();
    private Task<BillingResult?>? _connection;
    private Sale? _sale;
    private Action? _onPurchasesChanged;

    public PlayStore(IAppActivity screen, ILogger<PlayStore> logger)
        : this(screen, logger, CreateClient)
    {
    }

    // For the device tests, which have a client of their own.
    internal PlayStore(IAppActivity screen, ILogger<PlayStore> logger, Func<IPurchasesUpdatedListener, BillingClient> createClient)
    {
        _screen = screen;
        _logger = logger;
        _client = createClient(new PurchaseListener(OnPurchasesUpdated));
    }

    public void Start(Action onPurchasesChanged)
    {
        _onPurchasesChanged = onPurchasesChanged;
    }

    public void Dispose()
    {
        _onPurchasesChanged = null;
        _client.EndConnection();
    }

    public async Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken)
    {
        var result = await ConnectAsync(cancellationToken);
        if (IsPaymentImpossible(result))
        {
            return false;
        }

        Check(result);
        return true;
    }

    public async Task<IReadOnlyList<Product>> GetProductsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        var details = await GetDetailsAsync(ids, cancellationToken);
        return details.SelectMany(ToProducts).ToList();
    }

    public async Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions options)
    {
        var details = await GetDetailsAsync([product.Id], CancellationToken.None);
        var parameters = CreateParameters(details.FirstOrDefault(other => other.ProductId == product.Id), product, options);
        var activity = _screen.Activity as Activity
            ?? throw new InAppBillingException(InAppBillingError.StoreUnavailable, "The app isn't on the screen, so Google Play can't open its own.");
        var sale = new Sale(product.Id);
        lock (_lock)
        {
            _sale = sale;
        }

        activity.RunOnUiThread(() => Launch(activity, parameters, sale));
        var answer = await sale.Answer.Task;
        switch (answer.Result.ResponseCode)
        {
            case BillingResponseCode.UserCancelled:
                return new PurchaseResult(PurchaseStatus.Cancelled);
            case BillingResponseCode.ItemAlreadyOwned:
                var owned = (await GetPurchasesAsync(CancellationToken.None)).FirstOrDefault(purchase => purchase.ProductId == product.Id);
                return owned is null ? new PurchaseResult(PurchaseStatus.Pending) : new PurchaseResult(PurchaseStatus.Purchased, owned);
        }

        Check(answer.Result);
        var bought = answer.Purchases.First(purchase => purchase.Products.Contains(product.Id));
        if (bought.PurchaseState != PurchaseState.Purchased)
        {
            return new PurchaseResult(PurchaseStatus.Pending);
        }

        await AcknowledgeAsync(bought);
        return new PurchaseResult(PurchaseStatus.Purchased, ToPurchase(bought, product.Id, product.IsSubscription));
    }

    public async Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken)
    {
        Check(await ConnectAsync(cancellationToken));
        var purchases = new List<Purchase>();
        foreach (var type in new[] { BillingClient.ProductType.Subs, BillingClient.ProductType.Inapp })
        {
            var query = QueryPurchasesParams.NewBuilder().SetProductType(type).Build();
            var answer = await _client.QueryPurchasesAsync(query).WaitAsync(cancellationToken);
            Check(answer.Result);
            foreach (var purchase in answer.Purchases.Where(purchase => purchase.PurchaseState == PurchaseState.Purchased))
            {
                await AcknowledgeAsync(purchase);
                purchases.AddRange(purchase.Products.Select(id => ToPurchase(purchase, id, type == BillingClient.ProductType.Subs)));
            }
        }

        return purchases;
    }

    // Google Play keeps what it reads up to date by itself.
    public Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken)
    {
        return GetPurchasesAsync(cancellationToken);
    }

    public async Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken)
    {
        Check(await ConnectAsync(cancellationToken));
        var parameters = ConsumeParams.NewBuilder().SetPurchaseToken(purchase.Token).Build();
        var answer = await _client.ConsumeAsync(parameters).WaitAsync(cancellationToken);
        Check(answer.BillingResult);
    }

    private static BillingClient CreateClient(IPurchasesUpdatedListener listener)
    {
        // Google Play demands these two for apps that sell one-time products and prepaid plans, which a user may pay later in cash.
        var pending = PendingPurchasesParams.NewBuilder().EnableOneTimeProducts().EnablePrepaidPlans().Build();
        return BillingClient.NewBuilder(Application.Context)
            .SetListener(listener)
            .EnablePendingPurchases(pending)
            .EnableAutoServiceReconnection()
            .Build();
    }

    private static bool IsPaymentImpossible(BillingResult? result)
    {
        return result?.ResponseCode is BillingResponseCode.BillingUnavailable or BillingResponseCode.FeatureNotSupported;
    }

    // Null when Google Play went away before it answered.
    private static void Check(BillingResult? result)
    {
        if (result?.ResponseCode == BillingResponseCode.Ok)
        {
            return;
        }

        var error = result?.ResponseCode switch
        {
            BillingResponseCode.NetworkError => InAppBillingError.NoNetwork,
            null or BillingResponseCode.ServiceUnavailable or BillingResponseCode.ServiceDisconnected or BillingResponseCode.ServiceTimeout =>
                InAppBillingError.StoreUnavailable,
            BillingResponseCode.BillingUnavailable or BillingResponseCode.FeatureNotSupported => InAppBillingError.PaymentsNotAllowed,
            BillingResponseCode.ItemUnavailable => InAppBillingError.ProductNotAvailable,
            BillingResponseCode.ItemNotOwned => InAppBillingError.NotOwned,
            _ => InAppBillingError.Unknown,
        };
        throw new InAppBillingException(
            error, result is null ? "Google Play went away before it answered." : $"Google Play answered {result.ResponseCode}: {result.DebugMessage}");
    }

    private static IEnumerable<Product> ToProducts(ProductDetails details)
    {
        var price = details.GetOneTimePurchaseOfferDetails();
        if (price is null)
        {
            return PlayPlans.ToProducts(details.ProductId, details.Name, details.Description, ReadOffers(details));
        }

        return
        [
            new Product
            {
                Id = details.ProductId,
                Name = details.Name,
                Description = details.Description,
                Price = price.PriceAmountMicros / 1_000_000m,
                CurrencyCode = price.PriceCurrencyCode,
                FormattedPrice = price.FormattedPrice,
            },
        ];
    }

    private static List<PlayOffer> ReadOffers(ProductDetails details)
    {
        return (details.GetSubscriptionOfferDetails() ?? [])
            .Select(offer => new PlayOffer(
                offer.BasePlanId,
                offer.OfferId,
                offer.OfferTags.ToList(),
                offer.OfferToken,
                offer.PricingPhases.PricingPhaseList
                    .Select(phase => new PlayPhase(
                        phase.FormattedPrice, phase.PriceAmountMicros, phase.PriceCurrencyCode, phase.BillingPeriod, phase.BillingCycleCount))
                    .ToList()))
            .ToList();
    }

    private static BillingFlowParams CreateParameters(ProductDetails? details, Product product, PurchaseOptions options)
    {
        var offers = details is null ? [] : ReadOffers(details);
        if (details is null || (product.PlanId is not null && offers.All(offer => offer.PlanId != product.PlanId)))
        {
            throw new InAppBillingException(InAppBillingError.ProductNotAvailable, $"Google Play doesn't sell {product.Id} {product.PlanId}.");
        }

        var item = BillingFlowParams.ProductDetailsParams.NewBuilder().SetProductDetails(details);
        if (product.PlanId is not null)
        {
            item.SetOfferToken(PlayPlans.Choose(offers, product.PlanId).Token);
        }

        var parameters = BillingFlowParams.NewBuilder().SetProductDetailsParamsList([item.Build()]);
        if (options.AccountToken is not null)
        {
            parameters.SetObfuscatedAccountId(options.AccountToken.Value.ToString("D", CultureInfo.InvariantCulture));
        }

        // For another plan of the same product Google Play does it by itself, as the Play Console says.
        if (options.Replaces is not null && options.Replaces.ProductId != product.Id)
        {
            parameters.SetSubscriptionUpdateParams(
                BillingFlowParams.SubscriptionUpdateParams.NewBuilder().SetOldPurchaseToken(options.Replaces.Token).Build());
        }

        return parameters.Build();
    }

    private static Purchase ToPurchase(Android.BillingClient.Api.Purchase purchase, string productId, bool isSubscription)
    {
        var isAccountKnown = Guid.TryParse(purchase.AccountIdentifiers?.ObfuscatedAccountId, out var account);
        return new Purchase
        {
            ProductId = productId,
            OrderId = purchase.OrderId,
            Token = purchase.PurchaseToken,
            PurchasedAt = DateTimeOffset.FromUnixTimeMilliseconds(purchase.PurchaseTime),
            WillRenew = isSubscription ? purchase.IsAutoRenewing : null,
            Quantity = purchase.Quantity,
            AccountToken = isAccountKnown ? account : null,
        };
    }

    private Task<BillingResult?> ConnectAsync(CancellationToken cancellationToken)
    {
        lock (_lock)
        {
            // A connection that failed is tried again by the next call.
            if (_connection is null || (_connection.IsCompleted && !_client.IsReady))
            {
                _connection = _client.StartConnectionAsync()!;
            }

            return _connection.WaitAsync(cancellationToken);
        }
    }

    private async Task<IReadOnlyList<ProductDetails>> GetDetailsAsync(IReadOnlyList<string> ids, CancellationToken cancellationToken)
    {
        Check(await ConnectAsync(cancellationToken));
        var details = new List<ProductDetails>();
        // One question can only be about one type, and an id doesn't tell its type.
        foreach (var type in new[] { BillingClient.ProductType.Subs, BillingClient.ProductType.Inapp })
        {
            var products = ids
                .Select(id => QueryProductDetailsParams.Product.NewBuilder().SetProductId(id).SetProductType(type).Build())
                .ToList();
            var answer = await _client.QueryProductDetailsAsync(QueryProductDetailsParams.NewBuilder().SetProductList(products).Build())
                .WaitAsync(cancellationToken);
            Check(answer.Result);
            details.AddRange(answer.ProductDetails);
        }

        return details;
    }

    private void Launch(Activity activity, BillingFlowParams parameters, Sale sale)
    {
        try
        {
            var result = _client.LaunchBillingFlow(activity, parameters);
            if (result.ResponseCode != BillingResponseCode.Ok)
            {
                sale.Answer.TrySetResult(new PlayAnswer(result, []));
            }
        }
        catch (Exception exception)
        {
            sale.Answer.TrySetException(exception);
        }
    }

    // Also for purchases outside of the app, and for those that were approved while it runs.
    private void OnPurchasesUpdated(BillingResult result, IReadOnlyList<Android.BillingClient.Api.Purchase> purchases)
    {
        Sale? sale;
        lock (_lock)
        {
            sale = _sale;
        }

        var isAnswer = sale is not null
            && (result.ResponseCode != BillingResponseCode.Ok || purchases.Any(purchase => purchase.Products.Contains(sale.ProductId)))
            && sale.Answer.TrySetResult(new PlayAnswer(result, purchases));
        if (!isAnswer)
        {
            _onPurchasesChanged?.Invoke();
        }
    }

    // Google Play refunds a purchase that nobody has acknowledged for three days. The next look at the purchases tries it again.
    private async Task AcknowledgeAsync(Android.BillingClient.Api.Purchase purchase)
    {
        if (purchase.IsAcknowledged)
        {
            return;
        }

        var parameters = AcknowledgePurchaseParams.NewBuilder().SetPurchaseToken(purchase.PurchaseToken).Build();
        var result = await _client.AcknowledgePurchaseAsync(parameters);
        if (result.ResponseCode != BillingResponseCode.Ok)
        {
            _logger.LogWarning(
                "Google Play refunds the purchase {Order} when nobody acknowledges it for three days, which failed now: {Code} {Reason}",
                purchase.OrderId, result.ResponseCode, result.DebugMessage);
        }
    }

    // The user in front of Google Play's screen.
    private sealed class Sale(string productId)
    {
        public string ProductId { get; } = productId;

        public TaskCompletionSource<PlayAnswer> Answer { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed record PlayAnswer(BillingResult Result, IReadOnlyList<Android.BillingClient.Api.Purchase> Purchases);

    private sealed class PurchaseListener(Action<BillingResult, IReadOnlyList<Android.BillingClient.Api.Purchase>> onUpdated)
        : Java.Lang.Object, IPurchasesUpdatedListener
    {
        public void OnPurchasesUpdated(BillingResult result, IList<Android.BillingClient.Api.Purchase>? purchases)
        {
            onUpdated(result, purchases?.ToList() ?? []);
        }
    }
}
