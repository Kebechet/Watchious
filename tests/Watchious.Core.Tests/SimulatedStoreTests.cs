using Shouldly;
using Watchious.InAppBilling;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class SimulatedStoreTests
{
    private static readonly Product Monthly = FakeStore.CreateProduct("monthly", period: new BillingPeriod(1, BillingPeriodUnit.Month));
    private static readonly Product Yearly = FakeStore.CreateProduct("yearly", period: new BillingPeriod(1, BillingPeriodUnit.Year));
    private static readonly Product Coffee = FakeStore.CreateProduct("coffee");

    [Fact]
    public async Task Purchase_AsksTheUser()
    {
        // Arrange
        var questions = new List<string>();
        var watch = CreateWatch(true);
        watch.Confirm = (title, message) =>
        {
            questions.Add($"{title} {message}");
            return Task.FromResult(false);
        };
        var store = new SimulatedStore(watch, [Monthly, Coffee]);

        // Act
        var coffee = await store.PurchaseAsync(Coffee, new PurchaseOptions());
        var monthly = await store.PurchaseAsync(Monthly, new PurchaseOptions());

        // Assert
        coffee.ShouldBe(new PurchaseResult(PurchaseStatus.Cancelled));
        monthly.ShouldBe(new PurchaseResult(PurchaseStatus.Cancelled));
        questions.ShouldBe(["Buy coffee? €1.99", "Buy monthly? €1.99, renews until you cancel it"]);
        (await store.GetPurchasesAsync(TestContext.Current.CancellationToken)).ShouldBeEmpty();
    }

    [Fact]
    public async Task Subscription_RenewsWithTheMonthsOfTheCalendar()
    {
        // Arrange
        var clock = new ManualClock(new DateTimeOffset(2026, 1, 31, 8, 0, 0, TimeSpan.Zero));
        var store = new SimulatedStore(CreateWatch(true, clock), [Monthly]);
        await store.PurchaseAsync(Monthly, new PurchaseOptions());

        // Act
        var first = await ReadSingleAsync(store);
        clock.Advance(TimeSpan.FromDays(28));
        var second = await ReadSingleAsync(store);
        clock.Advance(TimeSpan.FromDays(31));
        var third = await ReadSingleAsync(store);

        // Assert
        (first.PurchasedAt.Day, first.ExpiresAt?.Day, first.ExpiresAt?.Month).ShouldBe((31, 28, 2));
        (second.PurchasedAt.Month, second.ExpiresAt?.Day, second.ExpiresAt?.Month).ShouldBe((2, 31, 3));
        (third.PurchasedAt.Month, third.ExpiresAt?.Day, third.ExpiresAt?.Month).ShouldBe((3, 30, 4));
        first.WillRenew.ShouldBe(true);
        third.OrderId.ShouldBe(first.OrderId);
    }

    [Fact]
    public async Task WearOS_DoesNotTellWhenASubscriptionRenews()
    {
        // Arrange
        var store = new SimulatedStore(CreateWatch(false), [Monthly]);

        // Act
        await store.PurchaseAsync(Monthly, new PurchaseOptions());

        // Assert
        (await ReadSingleAsync(store)).ExpiresAt.ShouldBeNull();
    }

    [Fact]
    public async Task ReplacedSubscription_IsGone()
    {
        // Arrange
        var store = new SimulatedStore(CreateWatch(true), [Monthly, Yearly]);
        var monthly = await store.PurchaseAsync(Monthly, new PurchaseOptions());

        // Act
        await store.PurchaseAsync(Yearly, new PurchaseOptions { Replaces = monthly.Purchase });

        // Assert
        (await ReadSingleAsync(store)).ProductId.ShouldBe("yearly");
    }

    [Fact]
    public async Task OtherPlanOfTheSameProduct_ReplacesTheFirst()
    {
        // Arrange
        var store = new SimulatedStore(CreateWatch(false), [Monthly with { PlanId = "a" }, Monthly with { PlanId = "b" }]);
        await store.PurchaseAsync(Monthly with { PlanId = "a" }, new PurchaseOptions());

        // Act
        var second = await store.PurchaseAsync(Monthly with { PlanId = "b" }, new PurchaseOptions());

        // Assert
        (await ReadSingleAsync(store)).Token.ShouldBe(second.Purchase!.Token);
    }

    [Fact]
    public async Task OneTimeProduct_IsSoldOnceUntilItIsConsumed()
    {
        // Arrange
        var questions = 0;
        var account = Guid.NewGuid();
        var watch = CreateWatch(true);
        watch.Confirm = (_, _) => Task.FromResult(++questions > 0);
        var store = new SimulatedStore(watch, [Coffee]);

        // Act
        var first = await store.PurchaseAsync(Coffee, new PurchaseOptions { AccountToken = account });
        var again = await store.PurchaseAsync(Coffee, new PurchaseOptions());
        await store.ConsumeAsync(first.Purchase.ShouldNotBeNull(), TestContext.Current.CancellationToken);
        var second = await store.PurchaseAsync(Coffee, new PurchaseOptions());

        // Assert
        again.ShouldBe(first);
        questions.ShouldBe(2);
        first.Purchase.AccountToken.ShouldBe(account);
        first.Purchase.WillRenew.ShouldBeNull();
        second.Purchase.ShouldNotBeNull().OrderId.ShouldNotBe(first.Purchase.OrderId);
        var gone = await Should.ThrowAsync<InAppBillingException>(() => store.ConsumeAsync(first.Purchase, CancellationToken.None));
        gone.Error.ShouldBe(InAppBillingError.NotOwned);
    }

    [Fact]
    public async Task ProductOfAnotherStore_IsNotSold()
    {
        // Arrange
        var store = new SimulatedStore(CreateWatch(true), [Monthly]);

        // Act
        var exception = await Should.ThrowAsync<InAppBillingException>(() => store.PurchaseAsync(Coffee, new PurchaseOptions()));

        // Assert
        exception.Error.ShouldBe(InAppBillingError.ProductNotAvailable);
    }

    private static async Task<Purchase> ReadSingleAsync(SimulatedStore store)
    {
        var purchases = await store.GetPurchasesAsync(TestContext.Current.CancellationToken);
        return purchases.ShouldHaveSingleItem();
    }

    private static FakeSimulatedWatch CreateWatch(bool isAppleWatch, ManualClock? clock = null)
    {
        return new FakeSimulatedWatch { IsAppleWatch = isAppleWatch, Clock = clock ?? new ManualClock() };
    }
}
