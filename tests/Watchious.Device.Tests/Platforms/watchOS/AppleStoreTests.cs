using Watchious.InAppBilling;
using Xunit;

namespace Watchious.DeviceTests;

// StoreKit in a simulator without an account and without products. Only a person can buy something.
public sealed class AppleStoreTests
{
    private readonly AppleStore _store = new();

    public async Task NobodyOwnsAnything()
    {
        // Arrange
        _store.Start(() => { });

        // Act
        var canPay = await _store.CanMakePaymentsAsync(CancellationToken.None);
        var purchases = await _store.GetPurchasesAsync(CancellationToken.None);

        // Assert
        Watch.Write($"StoreKit: can pay: {canPay}");
        Assert.Empty(purchases);
    }

    public async Task ProductsAnswer()
    {
        // Act
        string answer;
        try
        {
            var products = await _store.GetProductsAsync(["com.kebechet.watchious.nothing"], CancellationToken.None);
            answer = $"{products.Count} products";
        }
        catch (InAppBillingException exception)
        {
            answer = $"{exception.Error}: {exception.Message}";
        }

        // Assert
        Watch.Write($"StoreKit: {answer}");
        Assert.DoesNotContain("Unknown", answer);
        Assert.NotEqual("1 products", answer);
    }

    public async Task UnknownPurchaseCanNotBeConsumed()
    {
        // Arrange
        var purchase = new Purchase { ProductId = "coffee", OrderId = "12", Token = "", PurchasedAt = DateTimeOffset.UnixEpoch };

        // Act
        var exception = await Assert.ThrowsAsync<InAppBillingException>(() => _store.ConsumeAsync(purchase, CancellationToken.None));

        // Assert
        Assert.Equal(InAppBillingError.NotOwned, exception.Error);
    }
}
