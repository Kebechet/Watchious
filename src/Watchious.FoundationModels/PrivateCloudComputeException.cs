namespace Watchious.FoundationModels;

/// <summary>
/// Apple's model on Private Cloud Compute didn't answer. It is an IOException, as a page may catch from the client of any other model.
/// </summary>
/// <param name="error">Why there is no answer.</param>
/// <param name="message">What the watch said about it, for the log.</param>
/// <param name="resetsAt">When the user can ask again.</param>
public sealed class PrivateCloudComputeException(PrivateCloudComputeError error, string message, DateTimeOffset? resetsAt = null)
    : IOException(message)
{
    /// <summary>Why there is no answer.</summary>
    public PrivateCloudComputeError Error { get; } = error;

    /// <summary>When the user can ask again, after LimitReached or TooManyRequests. Null when the watch doesn't know.</summary>
    public DateTimeOffset? ResetsAt { get; } = resetsAt;
}

/// <summary>Why Apple's model on Private Cloud Compute didn't answer.</summary>
public enum PrivateCloudComputeError
{
    /// <summary>An error that has no name here. The message tells more.</summary>
    Unknown,

    /// <summary>The watch has no network.</summary>
    NoNetwork,

    /// <summary>The user has asked all of the day's questions.</summary>
    LimitReached,

    /// <summary>Too many questions in a short time. A later one is answered.</summary>
    TooManyRequests,

    /// <summary>Apple's servers don't answer now.</summary>
    ServiceUnavailable,

    /// <summary>The answer took too long.</summary>
    Timeout,

    /// <summary>The watch can't reach the model yet, as PrivateCloudComputeStatus.NotReady.</summary>
    NotReady,

    /// <summary>The conversation is longer than the model can read. Leave out its first messages.</summary>
    ConversationTooLong,

    /// <summary>The model doesn't know the language.</summary>
    LanguageNotSupported,
}
