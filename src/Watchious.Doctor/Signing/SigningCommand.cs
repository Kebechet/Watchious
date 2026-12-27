namespace Watchious.Doctor.Signing;

/// <param name="Identity">The certificate's fingerprint, or - for an ad hoc signature.</param>
/// <param name="ContainerProfile">The profile of an App Store package's iPhone stub.</param>
/// <param name="Problem">Why the app can't be signed, and what to do. The others are null then.</param>
public sealed record SigningResult(string? Profile, string? Identity, string? ContainerProfile, string? Problem)
{
    /// <summary>The profile of each extension, by its bundle identifier.</summary>
    public IReadOnlyList<KeyValuePair<string, string>> ExtensionProfiles { get; init; } = [];

    public IEnumerable<string> Lines =>
    [
        $"profile={Profile}",
        $"identity={Identity}",
        $"container-profile={ContainerProfile}",
        .. ExtensionProfiles.Select(extension => $"extension-profile={extension.Key}\t{extension.Value}"),
        $"problem={Problem?.ReplaceLineEndings(" ")}",
    ];
}

/// <summary>Finds what signs a build for a real Apple Watch, on the Mac that builds it. Xcode makes it if it is allowed to.</summary>
public sealed class SigningCommand(ICommandRunner runner, SigningSettings settings, TimeProvider time, TextWriter output)
{
    private const string Profiles = "https://developer.apple.com/account/resources/profiles";
    private static readonly TimeSpan _describeTimeout = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan _provisioningTimeout = TimeSpan.FromMinutes(10);

    public async Task<SigningResult> RunAsync()
    {
        var (mac, problem) = await DescribeAsync();
        if (mac is null)
        {
            return Failed($"{problem}.");
        }

        var companion = settings.CompanionProvision is null ? null : mac.Profiles.FirstOrDefault(profile => profile.IsNamed(settings.CompanionProvision));
        var request = new SigningRequest
        {
            BundleIdentifier = settings.BundleIdentifier,
            Provision = settings.Provision,
            Key = settings.Key,
            Kind = settings.ContainerBundleIdentifier is not null ? ProfileKind.AppStore : companion?.Kind ?? ProfileKind.Development,
            Watch = mac.Watch,
            Entitlements = mac.EntitlementsIn(settings.Entitlements),
        };
        (var choice, problem) = await ChooseAsync(request, settings.Entitlements, mac);
        if (problem is not null)
        {
            return Failed(problem);
        }

        var extensionProfiles = new List<KeyValuePair<string, string>>();
        foreach (var extension in settings.Extensions)
        {
            var extensionRequest = new SigningRequest
            {
                BundleIdentifier = extension.BundleIdentifier,
                Provision = extension.Provision,
                ProvisionProperty = ExtensionSettings.ProvisionProperty,
                Key = choice.Identity!.Fingerprint,
                Kind = choice.Profile!.Kind,
                Watch = mac.Watch,
                Entitlements = mac.EntitlementsIn(extension.Entitlements),
            };
            (var extensionChoice, problem) = await ChooseAsync(extensionRequest, extension.Entitlements, mac);
            if (problem is not null)
            {
                return Failed($"{problem} An extension of a watch app needs an App ID and a profile of its own.");
            }

            extensionProfiles.Add(new(extension.BundleIdentifier, extensionChoice.Profile!.Path));
        }

        var result = new SigningResult(choice.Profile!.Path, choice.Identity!.Fingerprint, null, null) { ExtensionProfiles = extensionProfiles };
        if (settings.ContainerBundleIdentifier is null)
        {
            return result;
        }

        var containerRequest = new SigningRequest
        {
            BundleIdentifier = settings.ContainerBundleIdentifier,
            Provision = settings.ContainerProvision,
            ProvisionProperty = "WatchiousContainerProvision",
            // One certificate signs the whole package.
            Key = choice.Identity.Fingerprint,
            Kind = ProfileKind.AppStore,
        };
        var container = SigningPicker.Pick(containerRequest, mac, time.GetUtcNow());
        if (container.Problem is not null)
        {
            return Failed($"{container.Problem}. An App Store package needs a second App Store profile, for the iPhone stub around the watch app, {settings.ContainerBundleIdentifier}: {Profiles}");
        }

        await TellAsync(containerRequest, container);
        return result with { ContainerProfile = container.Profile!.Path };
    }

    /// <summary>The profile and the certificate, made by Xcode if there are none and it is allowed to. Or why there are none.</summary>
    private async Task<(SigningChoice Choice, string? Problem)> ChooseAsync(SigningRequest request, string? entitlements, SigningDescription mac)
    {
        var choice = SigningPicker.Pick(request, mac, time.GetUtcNow());
        var isForXcode = request.IsAutomatic && request.Kind == ProfileKind.Development;
        var reason = choice.Problem;
        if (reason is not null && isForXcode && settings.IsProvisioningAllowed)
        {
            (choice, var problem) = await ProvisionAsync(request, entitlements, reason, mac);
            if (problem is not null)
            {
                return (choice, problem);
            }
        }

        if (choice.Problem is not null)
        {
            var advice = !request.IsAutomatic || settings.IsProvisioningAllowed ? string.Empty
                : isForXcode ? $" Let Xcode make what is missing with WatchiousAutomaticProvisioning=true, or make a profile and open it on the Mac: {Profiles}"
                : $" Make a profile for {Describe(request.Kind)} and open it on the Mac: {Profiles}";
            return (choice, $"{choice.Problem}.{advice}");
        }

        await TellAsync(request, choice);
        return (choice, null);
    }

    private static SigningResult Failed(string problem)
    {
        return new SigningResult(null, null, null, problem);
    }

    private static string Describe(ProfileKind kind)
    {
        return kind == ProfileKind.AppStore ? "the App Store" : "distribution";
    }

    private Task TellAsync(SigningRequest request, SigningChoice choice)
    {
        var profile = choice.Profile!;
        var identity = choice.Identity!;
        var certificate = identity == SigningIdentity.AdHoc ? "no certificate (ad hoc)" : $"'{identity.Name}' ({identity.Fingerprint})";
        return output.WriteLineAsync($"Watchious: signing {request.BundleIdentifier} with the profile '{profile.Name}' ({profile.Uuid}) and {certificate}");
    }

    private async Task<(SigningDescription? Mac, string? Problem)> DescribeAsync()
    {
        List<string> arguments = [settings.DescribeScript];
        foreach (var provision in settings.Extensions.Select(extension => extension.Provision).Prepend(settings.CompanionProvision).Prepend(settings.ContainerProvision).Prepend(settings.Provision))
        {
            if (provision is not null && File.Exists(provision))
            {
                arguments.AddRange(["--profile", provision]);
            }
        }

        if (settings.Watch is not null)
        {
            arguments.AddRange(["--watch", settings.Watch]);
        }

        foreach (var entitlements in settings.Extensions.Select(extension => extension.Entitlements).Prepend(settings.Entitlements).OfType<string>())
        {
            arguments.AddRange(["--entitlements", entitlements]);
        }

        var result = await runner.RunAsync(new Command("python3", arguments), _describeTimeout);
        return result.IsSuccess
            ? (SigningDescription.Parse(result.Output), null)
            : (null, $"{Path.GetFileName(settings.DescribeScript)} failed: {result.Problem}");
    }

    private async Task<(SigningChoice Choice, string? Problem)> ProvisionAsync(SigningRequest request, string? entitlements, string reason, SigningDescription mac)
    {
        var failed = SigningChoice.Failed(reason);
        var teams = mac.Identities.Where(identity => identity.IsForDevelopment && (settings.Key is null || identity.IsNamed(settings.Key)))
            .Select(identity => identity.Team)
            .OfType<string>()
            .Distinct()
            .ToArray();
        var team = settings.Team ?? (teams.Length == 1 ? teams[0] : null);
        if (team is null)
        {
            var known = teams.Length == 0 ? "It is on https://developer.apple.com/account, under Membership details" : $"The Mac has certificates of {string.Join(", ", teams)}";
            return (failed, $"{reason}. To make one, Xcode needs your team: set WatchiousDevelopmentTeam to its identifier. {known}.");
        }

        await output.WriteLineAsync($"Watchious: {reason}. Xcode makes a new one for the team {team}...");
        await output.FlushAsync();
        List<string> arguments =
        [
            settings.ProvisioningScript,
            settings.WorkDirectory,
            request.BundleIdentifier,
            team,
            settings.MinimumWatchOSVersion ?? string.Empty,
            entitlements ?? string.Empty,
            mac.Watch ?? string.Empty,
        ];
        if (settings.KeyPath is not null)
        {
            arguments.AddRange([settings.KeyPath, settings.KeyId ?? string.Empty, settings.KeyIssuer ?? string.Empty]);
        }

        var result = await runner.RunAsync(new Command("bash", arguments), _provisioningTimeout);
        // Whatever xcodebuild said: it can have made the profile and still have failed to sign its empty app.
        var (after, problem) = await DescribeAsync();
        if (after is null)
        {
            return (failed, $"{problem}.");
        }

        var choice = SigningPicker.Pick(request, after, time.GetUtcNow());
        return choice.Problem is null
            ? (choice, null)
            : (choice, $"{choice.Problem}. {ExplainXcode(result)}");
    }

    private static string ExplainXcode(CommandResult result)
    {
        var errors = $"{result.Error}\n{result.Output}".Split('\n', StringSplitOptions.TrimEntries)
            .Select(line => (Line: line, Start: line.IndexOf("error: ", StringComparison.Ordinal)))
            .Where(line => line.Start >= 0)
            .Select(line => line.Line[(line.Start + "error: ".Length)..])
            .Distinct()
            .Take(3)
            .ToArray();
        if (errors.Length == 0 && result.IsSuccess)
        {
            return "Xcode made no profile that fits either.";
        }

        var reason = $"Xcode couldn't make one: {(errors.Length > 0 ? string.Join(" ", errors) : result.Problem)}";
        // Over ssh, or on a CI machine.
        return reason.Contains("No Accounts", StringComparison.Ordinal) || reason.Contains("No Account for Team", StringComparison.Ordinal)
            ? $"{reason} Sign in to your Apple account in Xcode (Settings > Apple Accounts) on the Mac, or name an App Store Connect API key with WatchiousAppStoreConnectKeyPath, WatchiousAppStoreConnectKeyId and WatchiousAppStoreConnectIssuerId."
            : reason;
    }
}
