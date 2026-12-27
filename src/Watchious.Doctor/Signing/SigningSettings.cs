using Watchious.Tools;

namespace Watchious.Doctor.Signing;

/// <summary>What a build for a real Apple Watch says about its signature (Watchious.Sdk.watchOS.Signing.targets).</summary>
public sealed record SigningSettings
{
    public required string BundleIdentifier { get; init; }

    public string? Key { get; init; }

    public string? Provision { get; init; }

    /// <summary>The iPhone stub's bundle identifier, for an App Store package.</summary>
    public string? ContainerBundleIdentifier { get; init; }

    public string? ContainerProvision { get; init; }

    /// <summary>The profile of the iPhone app that embeds this watch app: the watch app's has to be of the same kind.</summary>
    public string? CompanionProvision { get; init; }

    /// <summary>The app's extensions, each with a profile of its own.</summary>
    public IReadOnlyList<ExtensionSettings> Extensions { get; init; } = [];

    /// <summary>WatchiousDevice: a UDID or a name.</summary>
    public string? Watch { get; init; }

    /// <summary>The app's entitlements, a property list.</summary>
    public string? Entitlements { get; init; }

    public string? MinimumWatchOSVersion { get; init; }

    /// <summary>Whether Xcode may change the developer account: make App IDs and profiles, register the watch.</summary>
    public bool IsProvisioningAllowed { get; init; }

    public string? Team { get; init; }

    /// <summary>An App Store Connect API key, for a Mac without an account in Xcode.</summary>
    public string? KeyPath { get; init; }

    public string? KeyId { get; init; }

    public string? KeyIssuer { get; init; }

    public required string DescribeScript { get; init; }

    public required string ProvisioningScript { get; init; }

    public required string WorkDirectory { get; init; }

    /// <summary>The file that the build reads the choice from.</summary>
    public required string Result { get; init; }

    public static SigningSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        return new SigningSettings
        {
            BundleIdentifier = file.Get("bundle-identifier")!,
            Key = file.Get("codesign-key"),
            Provision = file.Get("codesign-provision"),
            ContainerBundleIdentifier = file.Get("container-bundle-identifier"),
            ContainerProvision = file.Get("container-provision"),
            CompanionProvision = file.Get("companion-provision"),
            Extensions = [.. file.GetAll("extension").Select(ExtensionSettings.Parse)],
            Watch = file.Get("watch"),
            Entitlements = file.Get("entitlements"),
            MinimumWatchOSVersion = file.Get("minimum-watchos"),
            IsProvisioningAllowed = "true".Equals(file.Get("automatic-provisioning"), StringComparison.OrdinalIgnoreCase),
            Team = file.Get("team"),
            KeyPath = file.Get("key-path"),
            KeyId = file.Get("key-id"),
            KeyIssuer = file.Get("key-issuer"),
            DescribeScript = file.Get("describe-script")!,
            ProvisioningScript = file.Get("provisioning-script")!,
            WorkDirectory = file.Get("work-directory")!,
            Result = file.Get("result")!,
        };
    }
}
