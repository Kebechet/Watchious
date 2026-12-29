using Android.BillingClient.Api;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;
using Watchious.InAppBilling;
using Watchious.InAppBilling.WearOS;
using Xunit;

namespace Watchious.DeviceTests;

// Google Play's own library with a stand-in for its connection to Google Play (FakePlay.cs).
public sealed class PlayStoreTests : IDisposable
{
    private const string Plus =
        """
        {"productId":"plus","type":"subs","title":"Plus (Tests)","name":"Plus","description":"More of all","subscriptionOfferDetails":[
          {"basePlanId":"monthly","offerId":"trial","offerIdToken":"monthly-trial","offerTags":[],"pricingPhases":[
            {"priceAmountMicros":0,"priceCurrencyCode":"EUR","formattedPrice":"Free","billingPeriod":"P1W","billingCycleCount":1,"recurrenceMode":2},
            {"priceAmountMicros":1990000,"priceCurrencyCode":"EUR","formattedPrice":"€1.99","billingPeriod":"P1M","billingCycleCount":0,"recurrenceMode":1}]},
          {"basePlanId":"monthly","offerIdToken":"monthly-plan","offerTags":[],"pricingPhases":[
            {"priceAmountMicros":1990000,"priceCurrencyCode":"EUR","formattedPrice":"€1.99","billingPeriod":"P1M","billingCycleCount":0,"recurrenceMode":1}]},
          {"basePlanId":"yearly","offerIdToken":"yearly-plan","offerTags":[],"pricingPhases":[
            {"priceAmountMicros":14990000,"priceCurrencyCode":"EUR","formattedPrice":"€14.99","billingPeriod":"P1Y","billingCycleCount":0,"recurrenceMode":1}]}]}
        """;

    private const string Coffee =
        """
        {"productId":"coffee","type":"inapp","title":"Coffee (Tests)","name":"Coffee","description":"One cup",
         "oneTimePurchaseOfferDetails":{"priceAmountMicros":990000,"priceCurrencyCode":"EUR","formattedPrice":"€0.99"}}
        """;

    private readonly PlayStore _store;
    private FakePlay _play = null!;
    private int _changes;

    public PlayStoreTests(IServiceProvider services)
    {
        _store = new PlayStore(
            services.GetRequiredService<IAppActivity>(),
            services.GetRequiredService<ILogger<PlayStore>>(),
            listener => _play = new FakePlay(listener));
        _store.Start(() => _changes++);
        _play.Subscriptions.Add(Plus);
        _play.OneTimeProducts.Add(Coffee);
    }

    public void Dispose()
    {
        _store.Dispose();
    }

    public async Task ProductsAreRead()
    {
        // Act
        var products = await _store.GetProductsAsync(["plus", "coffee"], CancellationToken.None);

        // Assert
        Assert.Equal(
            "plus monthly Plus 1.99 EUR €1.99 1 Month; plus yearly Plus 14.99 EUR €14.99 1 Year; coffee  Coffee 0.99 EUR €0.99  ",
            string.Join("; ", products.Select(product => FormattableString.Invariant(
                $"{product.Id} {product.PlanId} {product.Name} {product.Price} {product.CurrencyCode} {product.FormattedPrice} {product.Period?.Count} {product.Period?.Unit}"))));
        Assert.Equal("One cup", products[2].Description);
        Assert.Equal(new IntroductoryPrice(0, "Free", new BillingPeriod(1, BillingPeriodUnit.Week), 1), Assert.Single(products[0].IntroductoryPrices));
        Assert.Equal(1, _play.Connections);
    }

    public async Task PurchaseIsAcknowledged()
    {
        // Arrange
        var account = Guid.NewGuid();
        _play.OnLaunched = () => _play.Answer(BillingResponseCode.Ok, Bought("plus", "token-1", account: account, isSubscription: true));
        var products = await _store.GetProductsAsync(["plus"], CancellationToken.None);

        // Act
        var result = await _store.PurchaseAsync(products[0], new PurchaseOptions { AccountToken = account });

        // Assert
        Assert.Equal(PurchaseStatus.Purchased, result.Status);
        Assert.Equal(
            new InAppBilling.Purchase
            {
                ProductId = "plus",
                OrderId = "order of token-1",
                Token = "token-1",
                PurchasedAt = DateTimeOffset.UnixEpoch.AddMilliseconds(1767225600000),
                WillRenew = true,
                AccountToken = account,
            },
            result.Purchase);
        Assert.Equal("token-1", string.Join(' ', _play.Acknowledged));
        Assert.True(_play.WasLaunchedOnMainThread);
        Assert.Equal(account.ToString(), _play.Launched!.Zze());
        Assert.Equal("monthly-trial", GetOfferToken());
        Assert.Equal(0, _changes);
    }

    public async Task OtherSubscriptionReplacesTheRunningOne()
    {
        // Arrange
        _play.OnLaunched = () => _play.Answer(BillingResponseCode.UserCancelled);
        var products = await _store.GetProductsAsync(["plus"], CancellationToken.None);
        var running = new InAppBilling.Purchase { ProductId = "basic", Token = "token-of-basic", PurchasedAt = DateTimeOffset.UnixEpoch };

        // Act
        var result = await _store.PurchaseAsync(products[1], new PurchaseOptions { Replaces = running });
        var replaced = GetReplacedToken();
        await _store.PurchaseAsync(products[1], new PurchaseOptions { Replaces = running with { ProductId = "plus" } });

        // Assert
        Assert.Equal(new PurchaseResult(PurchaseStatus.Cancelled), result);
        Assert.Equal("yearly-plan", GetOfferToken());
        Assert.Equal("token-of-basic", replaced);
        Assert.Null(GetReplacedToken());
    }

    public async Task PaymentThatComesLaterIsPending()
    {
        // Arrange
        _play.OnLaunched = () => _play.Answer(BillingResponseCode.Ok, Bought("coffee", "token-1", isPending: true));
        var coffee = await ReadCoffeeAsync();

        // Act
        var result = await _store.PurchaseAsync(coffee, new PurchaseOptions());
        _play.Purchases.Add(Bought("coffee", "token-1", isPending: true));
        var before = await _store.GetPurchasesAsync(CancellationToken.None);
        _play.Purchases[0] = Bought("coffee", "token-1");
        _play.Answer(BillingResponseCode.Ok, Bought("coffee", "token-1"));
        var after = await _store.GetPurchasesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(new PurchaseResult(PurchaseStatus.Pending), result);
        Assert.Empty(before);
        Assert.Equal(1, _changes);
        Assert.Equal("token-1", Assert.Single(after).Token);
        Assert.Null(after[0].WillRenew);
        Assert.Equal("token-1", string.Join(' ', _play.Acknowledged));
    }

    public async Task PurchaseThatTheUserHasIsReturned()
    {
        // Arrange
        _play.Purchases.Add(Bought("coffee", "token-1", isAcknowledged: true));
        _play.LaunchResult = BillingResponseCode.ItemAlreadyOwned;
        var coffee = await ReadCoffeeAsync();

        // Act
        var result = await _store.PurchaseAsync(coffee, new PurchaseOptions());

        // Assert
        Assert.Equal((PurchaseStatus.Purchased, "token-1"), (result.Status, result.Purchase?.Token));
        Assert.Empty(_play.Acknowledged);
    }

    public async Task ConsumedPurchaseIsGone()
    {
        // Arrange
        _play.Purchases.Add(Bought("coffee", "token-1", quantity: 3));
        var purchase = Assert.Single(await _store.GetPurchasesAsync(CancellationToken.None));

        // Act
        await _store.ConsumeAsync(purchase, CancellationToken.None);
        var again = await Assert.ThrowsAsync<InAppBillingException>(() => _store.ConsumeAsync(purchase, CancellationToken.None));

        // Assert
        Assert.Equal(3, purchase.Quantity);
        Assert.Empty(await _store.GetPurchasesAsync(CancellationToken.None));
        Assert.Equal(InAppBillingError.NotOwned, again.Error);
    }

    public async Task ErrorsHaveTheirNames()
    {
        // Act
        var errors = new List<string>();
        foreach (var code in new[]
        {
            BillingResponseCode.NetworkError, BillingResponseCode.ServiceUnavailable, BillingResponseCode.ServiceDisconnected,
            BillingResponseCode.BillingUnavailable, BillingResponseCode.ItemUnavailable, BillingResponseCode.DeveloperError,
        })
        {
            _play.QueryResult = code;
            var exception = await Assert.ThrowsAsync<InAppBillingException>(() => _store.GetPurchasesAsync(CancellationToken.None));
            errors.Add($"{exception.Error}");
        }

        // Assert
        Assert.Equal("NoNetwork StoreUnavailable StoreUnavailable PaymentsNotAllowed ProductNotAvailable Unknown", string.Join(' ', errors));
    }

    public async Task ProductThatIsNoLongerSoldSaysSo()
    {
        // Arrange
        var products = await _store.GetProductsAsync(["plus", "coffee"], CancellationToken.None);
        _play.OneTimeProducts.Clear();

        // Act
        var gone = await Assert.ThrowsAsync<InAppBillingException>(() => _store.PurchaseAsync(products[2], new PurchaseOptions()));
        var plan = await Assert.ThrowsAsync<InAppBillingException>(
            () => _store.PurchaseAsync(products[0] with { PlanId = "weekly" }, new PurchaseOptions()));

        // Assert
        Assert.Equal((InAppBillingError.ProductNotAvailable, InAppBillingError.ProductNotAvailable), (gone.Error, plan.Error));
        Assert.Null(_play.Launched);
    }

    public async Task ConnectionIsTriedAgain()
    {
        // Arrange
        _play.ConnectionResults.Enqueue(BillingResponseCode.ServiceUnavailable);
        _play.ConnectionResults.Enqueue(BillingResponseCode.BillingUnavailable);

        // Act
        var error = await Assert.ThrowsAsync<InAppBillingException>(() => _store.CanMakePaymentsAsync(CancellationToken.None));
        var canPay = await _store.CanMakePaymentsAsync(CancellationToken.None);
        var canPayLater = await _store.CanMakePaymentsAsync(CancellationToken.None);
        await _store.GetPurchasesAsync(CancellationToken.None);

        // Assert
        Assert.Equal(InAppBillingError.StoreUnavailable, error.Error);
        Assert.Equal((false, true), (canPay, canPayLater));
        Assert.Equal(3, _play.Connections);
    }

    // The real library. An emulator without an account has no store.
    public async Task RealGooglePlayAnswers()
    {
        // Arrange
        using var store = new PlayStore(new NoActivity(), Microsoft.Extensions.Logging.Abstractions.NullLogger<PlayStore>.Instance);
        using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(60));

        // Act
        string answer;
        try
        {
            var canPay = await store.CanMakePaymentsAsync(limit.Token);
            answer = $"can pay: {canPay}, {(canPay ? (await store.GetPurchasesAsync(limit.Token)).Count : 0)} purchases";
        }
        catch (InAppBillingException exception)
        {
            answer = $"{exception.Error}: {exception.Message}";
        }

        // Assert
        Watch.Write($"Google Play: {answer}");
        Assert.NotEmpty(answer);
    }

    private static string Bought(
        string product, string token, Guid? account = null, bool isSubscription = false, bool isPending = false, bool isAcknowledged = false, int quantity = 1)
    {
        var fields = new List<string>
        {
            $"\"orderId\":\"order of {token}\"",
            $"\"productIds\":[\"{product}\"]",
            $"\"purchaseToken\":\"{token}\"",
            "\"purchaseTime\":1767225600000",
            // As Google Play sends it: 4 stands for pending.
            $"\"purchaseState\":{(isPending ? 4 : 0)}",
            $"\"acknowledged\":{(isAcknowledged ? "true" : "false")}",
            $"\"quantity\":{quantity}",
        };
        if (account is not null)
        {
            fields.Add($"\"obfuscatedAccountId\":\"{account}\"");
        }

        if (isSubscription)
        {
            fields.Add("\"autoRenewing\":true");
        }

        return $"{{{string.Join(',', fields)}}}";
    }

    // The library has no public names for what a purchase was started with.
    private string? GetOfferToken()
    {
        return _play.Launched!.Zzk().Cast<BillingFlowParams.ProductDetailsParams>().Single().Zzb();
    }

    private string? GetReplacedToken()
    {
#pragma warning disable CS0618 // The library itself still reads it there.
        return _play.Launched!.Zzh();
#pragma warning restore CS0618
    }

    private async Task<Product> ReadCoffeeAsync()
    {
        var products = await _store.GetProductsAsync(["coffee"], CancellationToken.None);
        return products.Single(product => product.Id == "coffee");
    }

    private sealed class NoActivity : IAppActivity
    {
        public object? Activity => null;
    }
}
