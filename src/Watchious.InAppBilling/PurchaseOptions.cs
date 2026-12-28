namespace Watchious.InAppBilling;

/// <summary>More about a purchase.</summary>
public sealed record PurchaseOptions
{
    /// <summary>
    /// The user's account in the app, which comes back with the purchase and in the store's messages to a server. Give a random id that
    /// only the app's server connects with the user, never one that says who the user is.
    /// </summary>
    public Guid? AccountToken { get; init; }

    /// <summary>
    /// The subscription that this one replaces, for a change from the monthly to the yearly one. ⚠️ Without it Google Play sells a second
    /// subscription besides the first, unless both are base plans of the same product. An Apple Watch replaces a subscription of the same
    /// group in App Store Connect by itself.
    /// </summary>
    public Purchase? Replaces { get; init; }
}
