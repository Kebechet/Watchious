namespace Watchious.AppIntents;

/// <summary>An IAppIntent throws it when it can't be done, such as without a network.</summary>
/// <remarks>The user gets only the message of this one. Any other exception is a fault of the app, and goes where its other errors go.</remarks>
/// <param name="message">What Siri says and the Shortcuts app shows, in the user's language.</param>
/// <param name="innerException">The cause, if any.</param>
public sealed class AppIntentException(string message, Exception? innerException = null) : Exception(message, innerException);
