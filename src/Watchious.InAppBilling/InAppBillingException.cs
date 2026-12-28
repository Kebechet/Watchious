namespace Watchious.InAppBilling;

/// <summary>The store couldn't do what the app asked for.</summary>
/// <param name="error">Why.</param>
/// <param name="message">What the store said about it, for the log.</param>
public sealed class InAppBillingException(InAppBillingError error, string message) : Exception(message)
{
    /// <summary>Why the store couldn't do it.</summary>
    public InAppBillingError Error { get; } = error;
}

/// <summary>Why a store couldn't do what the app asked for.</summary>
public enum InAppBillingError
{
    /// <summary>An error that has no name here. The message tells more.</summary>
    Unknown,

    /// <summary>The watch has no network.</summary>
    NoNetwork,

    /// <summary>The store doesn't answer now. Try it again later.</summary>
    StoreUnavailable,

    /// <summary>
    /// This user can't buy: nobody is signed in to the store, there is none on the watch, or payments are turned off, such as by the
    /// parents.
    /// </summary>
    PaymentsNotAllowed,

    /// <summary>The store doesn't sell the product, or not in the user's country.</summary>
    ProductNotAvailable,

    /// <summary>The user doesn't own the purchase any more.</summary>
    NotOwned,

    /// <summary>The purchase isn't signed by the store, so somebody may have forged it. The app must not give the user anything for it.</summary>
    NotVerified,
}
