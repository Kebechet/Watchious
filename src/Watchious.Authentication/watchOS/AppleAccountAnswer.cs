using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Authentication;

// What Authentication.swift answers.
internal sealed record AppleAccountAnswer(AppleUser? User, AppleCredentialState CredentialState, int? Error, string? Message)
{
    // ASAuthorizationError.canceled
    private const int Cancelled = 1001;

    public static AppleAccountAnswer Read(string json)
    {
        var answer = JsonSerializer.Deserialize(json, AppleAccountJsonContext.Default.AppleAccountAnswer)
            ?? throw new InvalidOperationException("Sign in with Apple gave no answer.");
        if (answer.Error == Cancelled)
        {
            throw new TaskCanceledException("The user said no.");
        }

        if (answer.Error is not null)
        {
            // Apple's own message is as short as "The operation couldn't be completed" for the first two reasons.
            throw new InvalidOperationException(
                $"Sign in with Apple failed ({answer.Error}: {answer.Message}). It needs <WatchiousEntitlement Include=\"SignInWithApple\" /> "
                + "in the app's project, the capability on the App ID, and a watch with an Apple account and a passcode.");
        }

        return answer;
    }

    public AppleSignInResult GetAccount()
    {
        var user = User ?? throw new InvalidOperationException("Sign in with Apple gave no user.");
        return new AppleSignInResult
        {
            UserId = user.Id,
            IdToken = user.IdToken,
            AuthorizationCode = user.AuthorizationCode,
            State = user.State,
            Email = user.Email,
            Name = user.Name,
            GivenName = user.GivenName,
            FamilyName = user.FamilyName,
            RealUserStatus = user.RealUserStatus,
        };
    }
}

internal sealed record AppleUser(
    string Id,
    string? IdToken,
    string? AuthorizationCode,
    string? State,
    string? Email,
    string? Name,
    string? GivenName,
    string? FamilyName,
    AppleRealUserStatus RealUserStatus);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppleAccountAnswer))]
internal sealed partial class AppleAccountJsonContext : JsonSerializerContext;
