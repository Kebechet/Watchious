using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Watchious.Essentials;

/// <summary>What the server gave the app after the sign-in.</summary>
/// <param name="AccessToken">Goes with each request to the app's server.</param>
/// <param name="RefreshToken">
/// Gets a new access token. Null when the server gives none; most give one only for the scope "offline_access".
/// </param>
/// <param name="ExpiresAt">When the access token ends.</param>
/// <param name="IdToken">Who the user is. It comes with the scope "openid".</param>
public sealed record OAuthTokens(string AccessToken, string? RefreshToken = null, DateTimeOffset? ExpiresAt = null, string? IdToken = null)
{
    /// <summary>
    /// The id of the app that got them from the server, when it isn't OAuthSignInOptions.ClientId, such as the phone app's. Only that
    /// one can renew them.
    /// </summary>
    public string? ClientId { get; init; }

    /// <summary>
    /// Reads and writes tokens as JSON, for the payload of a phone message:
    /// {"AccessToken":"...","RefreshToken":"...","ExpiresAt":"2027-01-31T12:00:00Z"}
    /// </summary>
    public static JsonTypeInfo<OAuthTokens> JsonTypeInfo => OAuthJsonContext.Default.OAuthTokens;

    /// <inheritdoc />
    // Tokens don't belong into a log.
    public override string ToString()
    {
        return $"{nameof(OAuthTokens)} {{ {nameof(ExpiresAt)} = {ExpiresAt:O} }}";
    }
}

// Else the JSON of anything would read as tokens without an access token.
[JsonSourceGenerationOptions(RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull)]
[JsonSerializable(typeof(OAuthTokens))]
internal sealed partial class OAuthJsonContext : JsonSerializerContext;
