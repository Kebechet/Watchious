using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Watchious.Essentials;

// RefreshToken is null when the server gives none; most give one only for the scope "offline_access". IdToken comes with the
// scope "openid". ExpiresAt is the access token's.
public sealed record OAuthTokens(string AccessToken, string? RefreshToken = null, DateTimeOffset? ExpiresAt = null, string? IdToken = null)
{
    // For the payload of a phone message: {"AccessToken":"...","RefreshToken":"...","ExpiresAt":"2027-01-31T12:00:00Z"}
    public static JsonTypeInfo<OAuthTokens> JsonTypeInfo => OAuthJsonContext.Default.OAuthTokens;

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
