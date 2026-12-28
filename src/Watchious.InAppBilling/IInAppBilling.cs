namespace Watchious.InAppBilling;

/// <summary>
/// Sells the app's one-time products and subscriptions: StoreKit 2 on watchOS and Google Play's Billing Library on Wear OS.
/// </summary>
/// <remarks>
/// The store knows what the user owns, so an app asks GetPurchasesAsync instead of saving it. The products themselves are made in App Store
/// Connect and the Play Console. A call fails with <see cref="InAppBillingException"/>. In the preview, live mode and an app's tests a
/// store of Watchious's own sells the products that the app gives AddInAppBilling.
/// </remarks>
public interface IInAppBilling
{
    /// <summary>
    /// What the user owns may have changed: a purchase here, one that was approved later, a renewal, a refund, or a purchase on another of
    /// the user's devices. Read it with GetPurchasesAsync.
    /// </summary>
    /// <remarks>It comes on the platform's thread; a page updates itself through InvokeAsync.</remarks>
    event EventHandler? PurchasesChanged;

    /// <summary>Whether this user can buy something: there is a store on the watch, and payments aren't turned off.</summary>
    /// <param name="cancellationToken">Stops waiting for the store.</param>
    /// <returns>False without a store, or when it lets nobody buy.</returns>
    Task<bool> CanMakePaymentsAsync(CancellationToken cancellationToken = default);

    /// <summary>Reads the names and prices of products in the user's own currency and language.</summary>
    /// <remarks>
    /// On Wear OS a subscription comes once for each of its base plans, which <see cref="Product.PlanId"/> tells apart.
    /// </remarks>
    /// <param name="ids">The products' ids in the stores. An id that only the other store has does no harm.</param>
    /// <param name="cancellationToken">Stops waiting for the store.</param>
    /// <returns>The products that the store knows, in the order of the ids.</returns>
    /// <exception cref="InAppBillingException">The store doesn't answer.</exception>
    Task<IReadOnlyList<Product>> GetProductsAsync(IEnumerable<string> ids, CancellationToken cancellationToken = default);

    /// <summary>Opens the store's own screen, where the user buys the product or doesn't.</summary>
    /// <remarks>
    /// Watchious tells the store that the purchase has arrived, which Google Play refunds otherwise. ⚠️ What the user can buy again and
    /// again, such as coins, needs ConsumeAsync too, once the app has given it to the user.
    /// </remarks>
    /// <param name="product">A product of GetProductsAsync.</param>
    /// <param name="options">The user's account in the app, or the subscription that this one replaces.</param>
    /// <returns>Whether the user bought it. Closing the store's screen is Cancelled and not an exception.</returns>
    /// <exception cref="InAppBillingException">The store can't sell it.</exception>
    /// <exception cref="InvalidOperationException">The store's screen for another product is open.</exception>
    Task<PurchaseResult> PurchaseAsync(Product product, PurchaseOptions? options = null);

    /// <summary>
    /// Reads what the user owns now: subscriptions that run, and one-time products that nobody consumed. It works without a network too.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for the store.</param>
    /// <returns>The purchases, without those that wait for an approval or a payment.</returns>
    /// <exception cref="InAppBillingException">The store doesn't answer.</exception>
    Task<IReadOnlyList<Purchase>> GetPurchasesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Asks the store's servers for the user's purchases, for the button "Restore purchases" that Apple demands. An Apple Watch may ask for
    /// the password, so call it only when the user taps the button.
    /// </summary>
    /// <param name="cancellationToken">Stops waiting for the store.</param>
    /// <returns>As GetPurchasesAsync. When the user closes the question for the password, what the watch knows already.</returns>
    /// <exception cref="InAppBillingException">The store doesn't answer.</exception>
    Task<IReadOnlyList<Purchase>> RestorePurchasesAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Uses up a one-time product, such as coins, so that the user can buy it again. Call it once the app has saved what the user got for
    /// it: until then GetPurchasesAsync returns the purchase, also after a restart.
    /// </summary>
    /// <param name="purchase">The purchase of a one-time product. On an Apple Watch it has to be a consumable in App Store Connect.</param>
    /// <param name="cancellationToken">Stops waiting for the store.</param>
    /// <returns>A task that ends when the store knows it.</returns>
    /// <exception cref="InAppBillingException">The store doesn't answer, or the user doesn't own it any more.</exception>
    Task ConsumeAsync(Purchase purchase, CancellationToken cancellationToken = default);
}
