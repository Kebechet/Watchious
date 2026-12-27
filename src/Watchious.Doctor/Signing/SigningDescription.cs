using System.Text.Json;
using System.Text.Json.Serialization;

namespace Watchious.Doctor.Signing;

/// <summary>What a Mac can sign with (describe-signing.py).</summary>
/// <param name="Watch">The UDID of the watch that the app is for. Null when none was named, or the Mac doesn't know it.</param>
/// <param name="Entitlements">The keys of the entitlements that the app and its extensions ask for.</param>
public sealed record SigningDescription(IReadOnlyList<SigningIdentity> Identities, IReadOnlyList<ProvisioningProfile> Profiles, string? Watch, IReadOnlyList<EntitlementsFile> Entitlements)
{
    public IReadOnlyList<string> EntitlementsIn(string? path)
    {
        return Entitlements.FirstOrDefault(file => file.Path == path)?.Keys ?? [];
    }

    public static SigningDescription Parse(string output)
    {
        var values = output.Split('\n')
            .Select(line => line.Split('=', 2))
            .Where(parts => parts.Length == 2)
            .ToLookup(parts => parts[0], parts => parts[1]);
        return new SigningDescription(
            [.. values["identity"].Select(json => JsonSerializer.Deserialize(json, SigningJson.Default.SigningIdentity)!)],
            [.. values["profile"].Select(json => JsonSerializer.Deserialize(json, SigningJson.Default.ProvisioningProfile)!)],
            values["watch"].Select(json => JsonSerializer.Deserialize(json, SigningJson.Default.String)).FirstOrDefault(),
            [.. values["entitlements"].Select(json => JsonSerializer.Deserialize(json, SigningJson.Default.EntitlementsFile)!)]);
    }
}

public sealed record EntitlementsFile(string Path, IReadOnlyList<string> Keys);

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(SigningIdentity))]
[JsonSerializable(typeof(ProvisioningProfile))]
[JsonSerializable(typeof(EntitlementsFile))]
internal sealed partial class SigningJson : JsonSerializerContext;
