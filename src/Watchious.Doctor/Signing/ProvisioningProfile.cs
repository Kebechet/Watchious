using System.Text.Json.Serialization;

namespace Watchious.Doctor.Signing;

public enum ProfileKind
{
    Development,
    AdHoc,
    AppStore,
    Enterprise,
}

/// <summary>A provisioning profile on the Mac, as describe-signing.py prints it.</summary>
public sealed record ProvisioningProfile
{
    public required string Path { get; init; }

    public string Uuid { get; init; } = string.Empty;

    public string Name { get; init; } = string.Empty;

    /// <summary>The prefix, which is the team's in most cases, and the bundle identifier, which can end with a *.</summary>
    public required string ApplicationIdentifier { get; init; }

    public string Prefix { get; init; } = string.Empty;

    public DateTimeOffset? Created { get; init; }

    public DateTimeOffset? Expires { get; init; }

    public bool AllowsDebugging { get; init; }

    public bool AllowsEveryDevice { get; init; }

    public IReadOnlyList<string> Devices { get; init; } = [];

    /// <summary>The SHA-1 fingerprints of the certificates that it allows.</summary>
    public IReadOnlyList<string> Certificates { get; init; } = [];

    /// <summary>The keys of the entitlements that it allows.</summary>
    public IReadOnlyList<string> Entitlements { get; init; } = [];

    [JsonIgnore]
    public string BundleIdentifier => ApplicationIdentifier.StartsWith($"{Prefix}.", StringComparison.Ordinal)
        ? ApplicationIdentifier[(Prefix.Length + 1)..]
        : ApplicationIdentifier;

    [JsonIgnore]
    public bool IsWildcard => BundleIdentifier.EndsWith('*');

    [JsonIgnore]
    public ProfileKind Kind => AllowsDebugging ? ProfileKind.Development
        : AllowsEveryDevice ? ProfileKind.Enterprise
        : Devices.Count > 0 ? ProfileKind.AdHoc
        : ProfileKind.AppStore;

    public bool IsFor(string bundleIdentifier)
    {
        return IsWildcard
            ? bundleIdentifier.StartsWith(BundleIdentifier.TrimEnd('*'), StringComparison.Ordinal)
            : BundleIdentifier == bundleIdentifier;
    }

    /// <summary>Whether CodesignProvision names it: by its file, its UUID or its name.</summary>
    public bool IsNamed(string provision)
    {
        return Path == provision || string.Equals(Uuid, provision, StringComparison.OrdinalIgnoreCase) || Name == provision;
    }
}
