using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.InAppBilling;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class InAppBillingTests : IDisposable
{
    private static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

    private readonly FakeStore _store = new();
    private readonly FakeAppLifecycle _lifecycle = new();
    private readonly RecordingLoggerProvider _logs = new();
    private readonly ILoggerFactory _loggers;
    private readonly InAppBillingService _billing;

    public InAppBillingTests()
    {
        _loggers = LoggerFactory.Create(logging => logging.SetMinimumLevel(LogLevel.Trace).AddProvider(_logs));
        _billing = new InAppBillingService(_store, _lifecycle, TestWatchEvents.Unguarded, _loggers.CreateLogger<InAppBillingService>());
    }

    public void Dispose()
    {
        _billing.Dispose();
        _loggers.Dispose();
    }

    [Fact]
    public async Task Products_ComeInTheOrderOfTheIds()
    {
        // Arrange
        _store.Products.AddRange([
            FakeStore.CreateProduct("coffee"), FakeStore.CreateProduct("plus", "yearly"), FakeStore.CreateProduct("plus", "monthly")]);

        // Act
        var products = await _billing.GetProductsAsync(["plus", "coffee", "plus"], TestContext.Current.CancellationToken);

        // Assert
        products.Select(product => product.Id + product.PlanId).ShouldBe(["plusyearly", "plusmonthly", "coffee"]);
        _store.AskedIds.ShouldHaveSingleItem().ShouldBe(["plus", "coffee"]);
        _logs.Entries.ShouldBeEmpty();
    }

    [Fact]
    public async Task ProductsTheStoreDoesNotKnow_AreInTheLog()
    {
        // Arrange
        _store.Products.Add(FakeStore.CreateProduct("coffee"));

        // Act
        var products = await _billing.GetProductsAsync(["cofee", "coffee", "tea"], TestContext.Current.CancellationToken);

        // Assert
        products.Count.ShouldBe(1);
        _logs.Entries.ShouldHaveSingleItem().Message.ShouldBe("The store has no product with the id cofee, tea.");
    }

    [Fact]
    public async Task NoIds_DoNotAskTheStore()
    {
        // Act
        var products = await _billing.GetProductsAsync([], TestContext.Current.CancellationToken);

        // Assert
        products.ShouldBeEmpty();
        _store.AskedIds.ShouldBeEmpty();
    }

    [Fact]
    public async Task Purchase_TellsTheApp()
    {
        // Arrange
        var changes = 0;
        var account = Guid.NewGuid();
        var purchase = FakeStore.CreatePurchase("coffee");
        _store.Sell = _ => Task.FromResult(new PurchaseResult(PurchaseStatus.Purchased, purchase));
        _billing.PurchasesChanged += (_, _) => changes++;

        // Act
        var result = await _billing.PurchaseAsync(FakeStore.CreateProduct("coffee"), new PurchaseOptions { AccountToken = account });

        // Assert
        result.ShouldBe(new PurchaseResult(PurchaseStatus.Purchased, purchase));
        changes.ShouldBe(1);
        _store.Sales.ShouldHaveSingleItem().Options.AccountToken.ShouldBe(account);
    }

    [Theory]
    [InlineData(PurchaseStatus.Cancelled)]
    [InlineData(PurchaseStatus.Pending)]
    public async Task PurchaseWithoutPayment_ChangesNothing(PurchaseStatus status)
    {
        // Arrange
        var changes = 0;
        _store.Sell = _ => Task.FromResult(new PurchaseResult(status));
        _billing.PurchasesChanged += (_, _) => changes++;

        // Act
        var result = await _billing.PurchaseAsync(FakeStore.CreateProduct("coffee"));

        // Assert
        result.Status.ShouldBe(status);
        changes.ShouldBe(0);
    }

    [Fact]
    public async Task SecondTap_WaitsForTheSamePurchase()
    {
        // Arrange
        var screen = new TaskCompletionSource<PurchaseResult>();
        _store.Sell = _ => screen.Task;

        // Act
        var first = _billing.PurchaseAsync(FakeStore.CreateProduct("plus", "monthly"));
        var second = _billing.PurchaseAsync(FakeStore.CreateProduct("plus", "monthly"));
        var other = Should.Throw<InvalidOperationException>(() => { _ = _billing.PurchaseAsync(FakeStore.CreateProduct("plus", "yearly")); });
        screen.SetResult(new PurchaseResult(PurchaseStatus.Cancelled));
        await Task.WhenAll(first, second).WaitAsync(Limit, TestContext.Current.CancellationToken);
        await _billing.PurchaseAsync(FakeStore.CreateProduct("plus", "yearly")).WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        other.Message.ShouldBe("The store's screen for plus is still open.");
        _store.Sales.Select(sale => sale.Product.PlanId).ShouldBe(["monthly", "yearly"]);
    }

    [Fact]
    public async Task FailedPurchase_LetsTheUserTryAgain()
    {
        // Arrange
        _store.Failure = new InAppBillingException(InAppBillingError.NoNetwork, "No network.");

        // Act
        var exception = await Should.ThrowAsync<InAppBillingException>(() => _billing.PurchaseAsync(FakeStore.CreateProduct("coffee")));
        _store.Failure = null;
        var result = await _billing.PurchaseAsync(FakeStore.CreateProduct("tea"));

        // Assert
        exception.Error.ShouldBe(InAppBillingError.NoNetwork);
        result.Status.ShouldBe(PurchaseStatus.Cancelled);
    }

    [Fact]
    public void ChangeInTheStore_TellsTheApp()
    {
        // Arrange
        var changes = 0;
        _billing.PurchasesChanged += (_, _) => changes++;

        // Act
        _store.ChangePurchases();

        // Assert
        changes.ShouldBe(1);
    }

    [Fact]
    public async Task ReturnToTheApp_TellsOfARefund()
    {
        // Arrange
        var changes = 0;
        var changed = new TaskCompletionSource();
        _store.Purchases = [FakeStore.CreatePurchase("plus")];
        await _billing.GetPurchasesAsync(TestContext.Current.CancellationToken);
        _billing.PurchasesChanged += (_, _) =>
        {
            changes++;
            changed.TrySetResult();
        };
        _store.Purchases = [];

        // Act
        _lifecycle.ChangeTo(AppState.Background);
        var readsInTheBackground = _store.Reads;
        _lifecycle.ChangeTo(AppState.Active);
        await changed.Task.WaitAsync(Limit, TestContext.Current.CancellationToken);

        // Assert
        readsInTheBackground.ShouldBe(1);
        _store.Reads.ShouldBe(2);

        // Act
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _store.Reads.ShouldBe(3);
        changes.ShouldBe(1);
    }

    [Fact]
    public async Task ReturnToTheApp_WithTheSamePurchases_IsQuiet()
    {
        // Arrange
        var changes = 0;
        _store.Purchases = [FakeStore.CreatePurchase("plus", "1", "signed"), FakeStore.CreatePurchase("coffee", "2")];
        await _billing.GetPurchasesAsync(TestContext.Current.CancellationToken);
        _billing.PurchasesChanged += (_, _) => changes++;
        // Apple signs it anew, and the order may differ.
        _store.Purchases = [FakeStore.CreatePurchase("coffee", "2"), FakeStore.CreatePurchase("plus", "1", "signed again")];

        // Act
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _store.Reads.ShouldBe(2);
        changes.ShouldBe(0);
    }

    [Fact]
    public async Task ReturnToTheApp_AfterAConsumedPurchase_IsQuiet()
    {
        // Arrange
        var changes = 0;
        _store.Purchases = [FakeStore.CreatePurchase("plus"), FakeStore.CreatePurchase("coffee", "2")];
        var purchases = await _billing.GetPurchasesAsync(TestContext.Current.CancellationToken);
        _billing.PurchasesChanged += (_, _) => changes++;

        // Act
        await _billing.ConsumeAsync(purchases[1], TestContext.Current.CancellationToken);
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _store.Purchases.ShouldHaveSingleItem().ProductId.ShouldBe("plus");
        _store.Reads.ShouldBe(2);
        changes.ShouldBe(0);
    }

    [Fact]
    public void ReturnToTheApp_BeforeItAskedForPurchases_DoesNotAskTheStore()
    {
        // Arrange
        _billing.PurchasesChanged += (_, _) => { };

        // Act
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _store.Reads.ShouldBe(0);
    }

    [Fact]
    public async Task ReturnToTheApp_WithoutNetwork_IsQuiet()
    {
        // Arrange
        var changes = 0;
        await _billing.GetPurchasesAsync(TestContext.Current.CancellationToken);
        _billing.PurchasesChanged += (_, _) => changes++;
        _store.Failure = new InAppBillingException(InAppBillingError.NoNetwork, "No network.");

        // Act
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        changes.ShouldBe(0);
        _logs.Entries.ShouldHaveSingleItem().Level.ShouldBe(LogLevel.Debug);
    }

    [Fact]
    public async Task Dispose_StopsListening()
    {
        // Arrange
        var changes = 0;
        _store.Purchases = [FakeStore.CreatePurchase("plus")];
        await _billing.GetPurchasesAsync(TestContext.Current.CancellationToken);
        _billing.PurchasesChanged += (_, _) => changes++;
        _store.Purchases = [];

        // Act
        _billing.Dispose();
        _lifecycle.ChangeTo(AppState.Active);

        // Assert
        _lifecycle.HasSubscribers.ShouldBeFalse();
        _store.IsDisposed.ShouldBeTrue();
        _store.Reads.ShouldBe(1);
        changes.ShouldBe(0);
    }
}
