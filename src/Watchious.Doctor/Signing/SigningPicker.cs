namespace Watchious.Doctor.Signing;

public sealed record SigningRequest
{
    public const string Automatic = "Automatic";

    public required string BundleIdentifier { get; init; }

    /// <summary>CodesignProvision, or WatchiousContainerProvision for the iPhone stub of an App Store package.</summary>
    public string? Provision { get; init; }

    public string ProvisionProperty { get; init; } = "CodesignProvision";

    /// <summary>CodesignKey.</summary>
    public string? Key { get; init; }

    /// <summary>What a profile that the project doesn't name has to be for.</summary>
    public ProfileKind Kind { get; init; }

    /// <summary>The watch's UDID, if it is known.</summary>
    public string? Watch { get; init; }

    public IReadOnlyList<string> Entitlements { get; init; } = [];

    /// <summary>Whether the project leaves the profile to the build.</summary>
    public bool IsAutomatic => Provision is null || Provision.Equals(Automatic, StringComparison.OrdinalIgnoreCase);
}

/// <param name="Problem">Why nothing can sign the app, without a full stop. The other two are null then.</param>
public sealed record SigningChoice(ProvisioningProfile? Profile, SigningIdentity? Identity, string? Problem)
{
    public static SigningChoice Failed(string problem)
    {
        return new SigningChoice(null, null, problem);
    }
}

/// <summary>
/// Chooses the provisioning profile and the certificate for an app: of the profiles that a watch would accept, the one for
/// exactly this app before a wildcard one, and the newest first.
/// </summary>
public static class SigningPicker
{
    private const int NamedProfiles = 3;

    public static SigningChoice Pick(SigningRequest request, SigningDescription mac, DateTimeOffset now)
    {
        var key = request.Key is null || request.Key.Equals(SigningRequest.Automatic, StringComparison.OrdinalIgnoreCase) ? null : request.Key;
        var isAdHoc = key == SigningIdentity.AdHoc.Fingerprint;
        SigningIdentity[] identities = isAdHoc ? [SigningIdentity.AdHoc] : [.. mac.Identities.Where(identity => key is null || identity.IsNamed(key))];
        if (identities.Length == 0)
        {
            return SigningChoice.Failed(mac.Identities.Count == 0
                ? "the Mac has no certificate to sign with"
                : $"the Mac has no certificate '{key}', which CodesignKey names. It has {string.Join(", ", mac.Identities.Select(identity => $"'{identity.Name}'").Distinct())}");
        }

        var candidates = mac.Profiles
            .Where(profile => request.IsAutomatic || profile.IsNamed(request.Provision!))
            .Select(profile => new Candidate(profile, Allowed(profile, identities), Lacks(profile, request, identities, now)))
            .ToArray();
        var fitting = candidates.Where(candidate => candidate.Lacks.Count == 0)
            .OrderBy(candidate => candidate.Profile.IsWildcard)
            .ThenByDescending(candidate => candidate.Profile.BundleIdentifier.Length)
            .ThenByDescending(candidate => candidate.Profile.Created)
            .FirstOrDefault();
        return fitting is null
            ? SigningChoice.Failed(Explain(request, candidates))
            : new SigningChoice(fitting.Profile, fitting.Identity, null);
    }

    private static SigningIdentity? Allowed(ProvisioningProfile profile, SigningIdentity[] identities)
    {
        return identities.FirstOrDefault(identity => identity == SigningIdentity.AdHoc || profile.Certificates.Contains(identity.Fingerprint));
    }

    private static List<string> Lacks(ProvisioningProfile profile, SigningRequest request, SigningIdentity[] identities, DateTimeOffset now)
    {
        var lacks = new List<string>();
        if (!profile.IsFor(request.BundleIdentifier))
        {
            lacks.Add($"is for {profile.BundleIdentifier}");
        }

        if (request.IsAutomatic && profile.Kind != request.Kind)
        {
            lacks.Add($"is for {Describe(profile.Kind)}, not for {Describe(request.Kind)}");
        }

        if (profile.Expires <= now)
        {
            lacks.Add($"expired on {profile.Expires:yyyy-MM-dd}");
        }

        if (request.Watch is not null && profile.Kind is ProfileKind.Development or ProfileKind.AdHoc && !profile.Devices.Contains(request.Watch, StringComparer.OrdinalIgnoreCase))
        {
            lacks.Add($"doesn't have the watch {request.Watch}");
        }

        if (Allowed(profile, identities) is null)
        {
            lacks.Add(request.Key is null ? "is for a certificate that isn't on the Mac" : $"doesn't allow the certificate '{request.Key}'");
        }

        var missing = request.Entitlements.Except(profile.Entitlements).ToArray();
        if (missing.Length > 0)
        {
            lacks.Add($"doesn't allow the {(missing.Length == 1 ? "entitlement" : "entitlements")} {string.Join(", ", missing)}");
        }

        return lacks;
    }

    private static string Explain(SigningRequest request, Candidate[] candidates)
    {
        if (!request.IsAutomatic)
        {
            return candidates.Length == 0
                ? $"{request.ProvisionProperty} '{request.Provision}' is neither a .mobileprovision file nor the UUID or the name of an installed profile"
                : $"the provisioning profile that {request.ProvisionProperty} names can't sign {request.BundleIdentifier}: {Describe(candidates.MinBy(candidate => candidate.Lacks.Count)!)}";
        }

        if (candidates.Length == 0)
        {
            return "the Mac has no provisioning profile";
        }

        var closest = candidates.Where(candidate => candidate.Profile.IsFor(request.BundleIdentifier))
            .OrderBy(candidate => candidate.Lacks.Count)
            .ThenBy(candidate => candidate.Profile.IsWildcard)
            .ThenByDescending(candidate => candidate.Profile.Created)
            .ToArray();
        if (closest.Length == 0)
        {
            return $"none of the Mac's {candidates.Length} provisioning profiles is for {request.BundleIdentifier}";
        }

        var more = closest.Length > NamedProfiles ? $"; and {closest.Length - NamedProfiles} more" : string.Empty;
        return $"no provisioning profile for {request.BundleIdentifier} fits: {string.Join("; ", closest.Take(NamedProfiles).Select(Describe))}{more}";
    }

    private static string Describe(Candidate candidate)
    {
        return $"'{candidate.Profile.Name}' {string.Join(" and ", candidate.Lacks)}";
    }

    private static string Describe(ProfileKind kind)
    {
        return kind switch
        {
            ProfileKind.Development => "development",
            ProfileKind.AdHoc => "ad hoc distribution",
            ProfileKind.Enterprise => "enterprise distribution",
            _ => "the App Store",
        };
    }

    private sealed record Candidate(ProvisioningProfile Profile, SigningIdentity? Identity, List<string> Lacks);
}
