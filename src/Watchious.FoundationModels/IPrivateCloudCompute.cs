using Microsoft.Extensions.AI;

namespace Watchious.FoundationModels;

/// <summary>
/// Apple's language model on Private Cloud Compute, Apple's own servers. It needs neither an API key nor a server of the app's. It is
/// there on an Apple Watch only, with Apple Intelligence.
/// </summary>
/// <remarks>
/// It needs the entitlement PrivateCloudCompute, which Apple gives to members of the App Store Small Business Program:
/// https://developer.apple.com/private-cloud-compute/. The number of questions a day depends on the user's iCloud+ plan.
/// </remarks>
public interface IPrivateCloudCompute
{
    /// <summary>Whether the model answers this app now: Status is Available.</summary>
    bool IsAvailable { get; }

    /// <summary>Whether the model answers this app now, or why it doesn't.</summary>
    PrivateCloudComputeStatus Status { get; }

    /// <summary>Reads how much of the day's questions the user has left.</summary>
    /// <returns>The quota as the watch knows it now.</returns>
    /// <exception cref="Essentials.FeatureNotSupportedException">The watch doesn't have the model.</exception>
    PrivateCloudComputeQuota GetQuota();

    /// <summary>Shows the user how to get more questions a day, on Apple's own screen. For PrivateCloudComputeQuota.CanBeRaised.</summary>
    /// <exception cref="Essentials.FeatureNotSupportedException">The watch doesn't have the model.</exception>
    void ShowQuotaOptions();

    /// <summary>
    /// Creates a client for conversations in text. It throws FeatureNotSupportedException for a question on a watch without the model,
    /// and <see cref="PrivateCloudComputeException"/> when the model can't answer.
    /// </summary>
    /// <remarks>
    /// Of ChatOptions the model gets Instructions, Tools, ToolMode, ResponseFormat, Temperature, MaxOutputTokens, Reasoning.Effort, and TopK
    /// or TopP with Seed. UseFunctionInvocation of Microsoft.Extensions.AI calls the functions of Tools, and its GetResponseAsync of a type
    /// makes the answer an object. A message's DataContent can be a picture. JSON without a schema, a schema with a part that Apple's
    /// schemas can't describe, and other contents such as sounds or a UriContent throw NotSupportedException.
    /// </remarks>
    /// <returns>The client, such as for AddChatClient of Microsoft.Extensions.AI.</returns>
    IChatClient CreateChatClient();
}
