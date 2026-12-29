using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Watchious.Controls;
using Watchious.InAppBilling;
using Watchious.Samples.Counter;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

// The Counter sample's page of purchases.
public sealed class SampleStoreTests
{
    [Fact]
    public async Task Coffee_IsCountedOncePerPurchase()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await BuyAsync(watch, "Coffee");
        await watch.WaitForAsync("1 so far. Thank you!", cancellationToken: TestContext.Current.CancellationToken);
        await BuyAsync(watch, "Coffee");
        await watch.WaitForAsync("2 so far. Thank you!", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        var purchases = await watch.Services.GetRequiredService<IInAppBilling>().GetPurchasesAsync(TestContext.Current.CancellationToken);
        purchases.ShouldBeEmpty();
    }

    [Fact]
    public async Task OtherPlan_ReplacesTheFirst()
    {
        // Arrange
        await using var watch = await StartAsync();
        var billing = watch.Services.GetRequiredService<IInAppBilling>();

        // Act
        await BuyAsync(watch, "Monthly");
        await WaitUntilAsync(() => !watch.Find<Button>("Monthly").IsEnabled);
        await BuyAsync(watch, "Yearly");
        await WaitUntilAsync(() => !watch.Find<Button>("Yearly").IsEnabled);

        // Assert
        var purchases = await billing.GetPurchasesAsync(TestContext.Current.CancellationToken);
        purchases.ShouldHaveSingleItem().ProductId.ShouldBe("plus.yearly");
        watch.Find<Button>("Monthly").IsEnabled.ShouldBeTrue();
    }

    [Fact]
    public async Task CancelledPurchase_ChangesNothing()
    {
        // Arrange
        await using var watch = await StartAsync();

        // Act
        await watch.Find<Button>("Coffee").TapAsync();
        await watch.WaitForAsync("Buy Coffee?", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Cancel").TapAsync();
        await watch.WaitForAsync<Button>("Coffee", cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.Find("0 so far. Thank you!").IsShown.ShouldBeTrue();
    }

    [Fact]
    public async Task CoffeeThatIsAlreadyCounted_IsOnlyConsumed()
    {
        // Arrange
        var store = new FakeStore { Purchases = [FakeStore.CreatePurchase("coffee", "7")] };
        store.Products.Add(FakeStore.CreateProduct("coffee"));
        await using var watch = await StartAsync(store);
        await watch.WaitForAsync("1 so far. Thank you!", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        store.Purchases = [FakeStore.CreatePurchase("coffee", "7")];
        store.ChangePurchases();
        await WaitUntilAsync(() => store.Purchases.Count == 0);

        // Assert
        watch.Find("1 so far. Thank you!").IsShown.ShouldBeTrue();
        watch.FindAll("Watchious Plus").ShouldBeEmpty();
    }

    [Fact]
    public async Task PurchaseThatIsPaidLater_IsThankedForThen()
    {
        // Arrange
        var store = new FakeStore { Sell = _ => Task.FromResult(new PurchaseResult(PurchaseStatus.Pending)) };
        store.Products.Add(FakeStore.CreateProduct("coffee"));
        await using var watch = await StartAsync(store);
        await watch.WaitForAsync<Button>("coffee", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("coffee").TapAsync();
        await watch.WaitForAsync("It is yours as soon as it is paid.", cancellationToken: TestContext.Current.CancellationToken);

        // Act
        store.Purchases = [FakeStore.CreatePurchase("coffee")];
        store.ChangePurchases();

        // Assert
        await watch.WaitForAsync("Thank you!", cancellationToken: TestContext.Current.CancellationToken);
        watch.Find("1 so far. Thank you!").IsShown.ShouldBeTrue();
        watch.FindAll("It is yours as soon as it is paid.").ShouldBeEmpty();
    }

    [Fact]
    public async Task PlansOfGooglePlay_AreShownWithTheirTerms()
    {
        // Arrange
        var store = new FakeStore { Purchases = [FakeStore.CreatePurchase("plus")] };
        store.Products.Add(FakeStore.CreateProduct("plus", "monthly", new BillingPeriod(1, BillingPeriodUnit.Month)));
        store.Products.Add(FakeStore.CreateProduct("plus", "yearly", new BillingPeriod(1, BillingPeriodUnit.Year)));

        // Act
        await using var watch = await StartAsync(store);
        await watch.WaitForAsync("It is yours.", cancellationToken: TestContext.Current.CancellationToken);
        await watch.FindAll<Button>("plus")[1].TapAsync();
        await WaitUntilAsync(() => store.Sales.Count == 1);

        // Assert
        watch.FindAll<Button>("plus").Select(button => (button.GetAttribute("SecondaryText"), button.IsEnabled))
            .ShouldBe([("€1.99 a month", true), ("€1.99 a year", true)]);
        store.Sales[0].Product.PlanId.ShouldBe("yearly");
        store.Sales[0].Options.Replaces.ShouldBe(FakeStore.CreatePurchase("plus"));
    }

    [Theory]
    [InlineData(InAppBillingError.NoNetwork, "The watch has no network.")]
    [InlineData(InAppBillingError.PaymentsNotAllowed, "Nobody can buy something on this watch now.")]
    [InlineData(InAppBillingError.Unknown, "The store doesn't answer. Try it again later.")]
    public async Task StoreThatFails_SaysWhy(InAppBillingError error, string expected)
    {
        // Arrange
        var store = new FakeStore { Failure = new InAppBillingException(error, "It failed.") };

        // Act
        await using var watch = await StartAsync(store);
        await watch.WaitForAsync(expected, cancellationToken: TestContext.Current.CancellationToken);

        // Assert
        watch.FindAll<Button>().ShouldBeEmpty();
    }

    private static async Task BuyAsync(TestWatch watch, string product)
    {
        await watch.Find<Button>(product).TapAsync();
        await watch.WaitForAsync($"Buy {product}?", cancellationToken: TestContext.Current.CancellationToken);
        await watch.Find<Button>("Buy").TapAsync();
        await watch.WaitForAsync<Button>(product, cancellationToken: TestContext.Current.CancellationToken);
    }

    private static async Task WaitUntilAsync(Func<bool> isTrue)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        limit.CancelAfter(TimeSpan.FromSeconds(10));
        while (!isTrue())
        {
            await Task.Delay(10, limit.Token);
        }
    }

    private static Task<TestWatch> StartAsync(FakeStore? store = null)
    {
        return TestWatch.StartAsync(CounterApp.CreateWatchiousApp, new TestWatchOptions
        {
            Route = "/store",
            ConfigureServices = services =>
            {
                if (store is not null)
                {
                    services.AddSingleton<IStore>(store);
                    services.AddSingleton<IInAppBilling, InAppBillingService>();
                }
            },
        });
    }
}
