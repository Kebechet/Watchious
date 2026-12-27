using Watchious.Doctor.Signing;
using Watchious.Tools;

namespace Watchious.Doctor;

/// <summary>What the app's project says, written by Watchious.Sdk.Doctor.targets.</summary>
public sealed record DoctorSettings
{
    public required string Project { get; init; }

    public required IReadOnlyList<string> TargetFrameworks { get; init; }

    public required string BundleIdentifier { get; init; }

    public required Version MinimumWatchOSVersion { get; init; }

    public IReadOnlyList<string> TestedIOSSdkVersions { get; init; } = [];

    public string DotNet { get; init; } = "dotnet";

    /// <summary>user@host of the Mac that builds the watchOS app, for a computer that isn't one.</summary>
    public string? RemoteMac { get; init; }

    public string? RemoteSshOptions { get; init; }

    public string? RemoteDotNet { get; init; }

    public string? RuntimeIdentifier { get; init; }

    public string? CodesignKey { get; init; }

    public string? CodesignProvision { get; init; }

    /// <summary>The entitlements that the project declares, by their keys.</summary>
    public IReadOnlyList<string> Entitlements { get; init; } = [];

    public IReadOnlyList<ExtensionSettings> Extensions { get; init; } = [];

    /// <summary>WatchiousDevice: the Apple Watch's UDID or name.</summary>
    public string? Watch { get; init; }

    /// <summary>WatchiousAutomaticProvisioning: the build lets Xcode make a missing provisioning profile.</summary>
    public bool IsProvisioningAllowed { get; init; }

    public string? AndroidSdkDirectory { get; init; }

    public string? JavaSdkDirectory { get; init; }

    /// <summary>The script that describes a Mac (tools/describe-mac.sh).</summary>
    public required string MacScript { get; init; }

    /// <summary>The script that lists a Mac's certificates and provisioning profiles (tools/describe-signing.py).</summary>
    public required string SigningScript { get; init; }

    /// <summary>The troubleshooting page, up to the number of a diagnostic.</summary>
    public string HelpLink { get; init; } = string.Empty;

    public bool IsForRealAppleWatch => RuntimeIdentifier?.StartsWith("ios-", StringComparison.Ordinal) == true;

    public string? TargetFrameworkOf(string platform)
    {
        return TargetFrameworks.FirstOrDefault(framework => framework.Contains($"-{platform}", StringComparison.OrdinalIgnoreCase));
    }

    public static DoctorSettings Read(string path)
    {
        var file = SettingsFile.Read(path);
        return new DoctorSettings
        {
            Project = file.Get("project")!,
            TargetFrameworks = Split(file.Get("target-frameworks")),
            BundleIdentifier = file.Get("bundle-identifier") ?? string.Empty,
            MinimumWatchOSVersion = Version.Parse(file.Get("minimum-watchos")!),
            TestedIOSSdkVersions = Split(file.Get("tested-ios-sdks")),
            DotNet = file.Get("dotnet") ?? "dotnet",
            RemoteMac = file.Get("remote-mac"),
            RemoteSshOptions = file.Get("remote-ssh-options"),
            RemoteDotNet = file.Get("remote-dotnet"),
            RuntimeIdentifier = file.Get("runtime-identifier"),
            CodesignKey = file.Get("codesign-key"),
            CodesignProvision = file.Get("codesign-provision"),
            Entitlements = Split(file.Get("entitlements")),
            Extensions = [.. file.GetAll("extension").Select(ExtensionSettings.Parse)],
            Watch = file.Get("watch"),
            IsProvisioningAllowed = "true".Equals(file.Get("automatic-provisioning"), StringComparison.OrdinalIgnoreCase),
            AndroidSdkDirectory = file.Get("android-sdk"),
            JavaSdkDirectory = file.Get("java-sdk"),
            MacScript = file.Get("mac-script")!,
            SigningScript = file.Get("signing-script")!,
            HelpLink = file.Get("help-link") ?? string.Empty,
        };
    }

    private static string[] Split(string? list)
    {
        return (list ?? string.Empty).Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
    }
}
