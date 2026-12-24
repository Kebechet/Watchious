namespace Watchious.Doctor;

/// <summary>What a watchOS build needs, on this Mac or on the one that builds for another computer.</summary>
public sealed class MacChecks(ICommandRunner runner, DoctorSettings settings, string framework, bool isMac, TimeProvider time)
{
    private static readonly TimeSpan _timeout = TimeSpan.FromMinutes(3);
    private readonly string _area = isMac || settings.RemoteMac is null ? "watchOS" : $"watchOS, on {settings.RemoteMac}";

    /// <summary>net10.0 of net10.0-watchos.</summary>
    private readonly string _dotNetVersion = framework.Split('-')[0];

    public async IAsyncEnumerable<CheckResult> CheckAsync()
    {
        if (!isMac && settings.RemoteMac is null)
        {
            yield return CheckResult.Failed(_area, "a watchOS build needs a Mac. Name one that you can reach with ssh: -p:WatchiousRemoteMac=user@host", "018");
            yield break;
        }

        var result = await DescribeAsync();
        var mac = MacDescription.Parse(result.Output);
        if (!mac.IsComplete)
        {
            yield return CheckResult.Failed(_area, isMac ? $"describe-mac.sh failed: {result.Problem}" : ExplainSsh(result));
            yield break;
        }

        yield return CheckResult.Passed(_area, isMac ? $"macOS {mac.Get("macos")}" : $"ssh reaches the Mac (macOS {mac.Get("macos")})");

        foreach (var check in CheckDotNet(mac).Concat(CheckXcode(mac)))
        {
            yield return check;
        }

        if (settings.IsForRealAppleWatch)
        {
            foreach (var check in CheckSigning(mac))
            {
                yield return check;
            }
        }
    }

    private async Task<CommandResult> DescribeAsync()
    {
        var globalJson = GlobalJson.Find(Path.GetDirectoryName(settings.Project)!);
        var script = $"""
            WATCHIOUS_DOTNET={Quote(isMac ? settings.DotNet : settings.RemoteDotNet)}
            WATCHIOUS_FRAMEWORK={Quote(_dotNetVersion)}
            WATCHIOUS_GLOBAL_JSON={Quote(globalJson?.Content)}
            WATCHIOUS_ANDROID={(settings.TargetFrameworkOf("android") is null ? "false" : "true")}
            WATCHIOUS_SIGNING={(settings.IsForRealAppleWatch ? "true" : "false")}
            {await File.ReadAllTextAsync(settings.MacScript)}
            """.ReplaceLineEndings("\n");
        if (isMac)
        {
            return await runner.RunAsync(new Command("bash", ["-s"], script), _timeout);
        }

        // BatchMode: the builds can't answer a question either. tr, because Windows can add line endings of its own.
        string[] arguments = ["-o", "BatchMode=yes", "-o", "ConnectTimeout=15", .. SplitOptions(settings.RemoteSshOptions), settings.RemoteMac!, "tr -d '\\r' | bash -s"];
        return await runner.RunAsync(new Command("ssh", arguments, script), _timeout);
    }

    private string ExplainSsh(CommandResult result)
    {
        var mac = settings.RemoteMac;
        var output = $"{result.Error}\n{result.Output}";
        if (result.ExitCode is null)
        {
            return $"ssh didn't run: {result.Problem}";
        }

        if (output.Contains("Host key verification failed", StringComparison.Ordinal))
        {
            return $"this computer doesn't know the Mac's host key yet, or another one than before. Connect once and compare it: ssh {mac}";
        }

        if (output.Contains("Permission denied", StringComparison.Ordinal))
        {
            return $"the Mac refuses the login of {mac}. Add your public key (~/.ssh/id_ed25519.pub, made by ssh-keygen) to ~/.ssh/authorized_keys on the Mac.";
        }

        return $"ssh can't reach {mac}: {result.Problem}. Turn on Remote Login on the Mac (System Settings > General > Sharing), and check its name and that it is awake.";
    }

    private IEnumerable<CheckResult> CheckDotNet(MacDescription mac)
    {
        var dotNet = mac.Get("dotnet");
        if (dotNet is null)
        {
            yield return CheckResult.Failed(_area, settings.RemoteDotNet is null || isMac
                ? "there is no dotnet in ~/.dotnet, /usr/local/share/dotnet or the PATH. Install .NET: https://dotnet.microsoft.com/download"
                : $"there is no dotnet at {settings.RemoteDotNet}, which WatchiousRemoteDotnet names.");
            yield break;
        }

        var sdk = mac.Get("sdk");
        if (sdk is null)
        {
            yield return CheckResult.Failed(_area, $"{dotNet} can't pick a .NET SDK: {mac.Get("sdk-error")}");
            yield break;
        }

        var target = DotNet.MajorOf(_dotNetVersion);
        if (target > DotNet.MajorOf(sdk))
        {
            yield return CheckResult.Failed(_area, $"the app targets .NET {target}, and {dotNet} is .NET SDK {sdk}. Install .NET {target}: https://dotnet.microsoft.com/download");
            yield break;
        }

        yield return CheckResult.Passed(_area, $".NET SDK {sdk} ({dotNet})");

        var ios = MSBuildAnswer.Parse(mac.Get("ios") ?? string.Empty);
        if (ios is null)
        {
            yield return CheckResult.Failed(_area, $"MSBuild can't read a project for {_dotNetVersion}-ios: {mac.Get("ios")}");
            yield break;
        }

        var android = MSBuildAnswer.Parse(mac.Get("android") ?? string.Empty);
        string[] missing =
        [
            .. ios.Items("MissingWorkloadPack").Count > 0 ? ["ios"] : Array.Empty<string>(),
            .. android?.Items("MissingWorkloadPack").Count > 0 ? ["android"] : Array.Empty<string>(),
        ];
        if (missing.Length > 0)
        {
            var reason = missing.Contains("android") ? " (android too, as the app also targets Wear OS and the Mac restores all of it)" : string.Empty;
            yield return CheckResult.Failed(_area, $"a workload is missing: {string.Join(", ", missing)}{reason}. Install it on the Mac: {dotNet} workload install {string.Join(' ', missing)}");
        }

        if (missing.Contains("ios"))
        {
            yield break;
        }

        // Another .NET for iOS would ask for another Xcode, so a too old one says nothing about the Xcode that is there.
        var iosSdk = CheckIOSSdk(ios, sdk, mac.Get("workload-set"));
        yield return iosSdk;
        if (iosSdk.Outcome != CheckOutcome.Failed && mac.Get("xcode") is not null)
        {
            yield return CheckXcodeVersion(ios, mac.Get("xcode")!);
        }
    }

    private CheckResult CheckIOSSdk(MSBuildAnswer ios, string sdk, string? workloadSet)
    {
        var platform = ios.Property("TargetPlatformVersion");
        var isVersion = Version.TryParse(platform, out var platformVersion);
        if (isVersion && platformVersion < settings.MinimumWatchOSVersion)
        {
            var newer = DotNet.MajorOf(sdk) > DotNet.MajorOf(_dotNetVersion)
                ? $"Update the workloads (dotnet workload update), pick the .NET {DotNet.MajorOf(_dotNetVersion)} SDK for this app (dotnet new globaljson --sdk-version {TestedSdk} --roll-forward latestFeature, in the project's folder), or change {framework} to net{DotNet.MajorOf(sdk)}.0-watchos in the project."
                : $"Install .NET SDK {TestedSdk} or newer and its workloads: dotnet workload install ios android";
            return CheckResult.Failed(_area, $"a watch app needs .NET for iOS {settings.MinimumWatchOSVersion} or newer, and .NET SDK {sdk} builds {framework} with {platform}. {newer}", "011");
        }

        var version = ios.Property("_ShortPackageVersion");
        var isTested = version is not null && settings.TestedIOSSdkVersions.Contains(version);
        return isTested
            ? CheckResult.Passed(_area, $".NET for iOS {version} (workloads {workloadSet})")
            : CheckResult.Note(_area, $".NET for iOS {version} (workloads {workloadSet}) hasn't been tested with this Kebechet.Watchious.Sdk (tested: {string.Join(", ", settings.TestedIOSSdkVersions)}), so check that the app starts (WATCHIOUS003).");
    }

    /// <summary>The .NET SDK that brings one of the tested .NET for iOS versions for the app's .NET.</summary>
    private string TestedSdk => DotNet.MajorOf(_dotNetVersion) == 10 ? "10.0.404" : "11.0.100";

    private CheckResult CheckXcodeVersion(MSBuildAnswer ios, string xcode)
    {
        var asked = ios.Property("RecommendedXcodeVersion");
        if (asked is null || MajorMinor(xcode) == MajorMinor(asked))
        {
            return CheckResult.Passed(_area, $"Xcode {xcode}");
        }

        return CheckResult.Failed(_area, $"this .NET for iOS needs Xcode {asked}, and the Mac uses Xcode {xcode}. Install that Xcode (https://developer.apple.com/download/all), or the workloads for the one that is there (dotnet workload update --version <workload set>).");
    }

    private static string MajorMinor(string version)
    {
        return string.Join('.', version.Split('.').Concat(["0"]).Take(2));
    }

    private IEnumerable<CheckResult> CheckXcode(MacDescription mac)
    {
        if (mac.Get("xcode") is null)
        {
            yield return CheckResult.Failed(_area, $"the Mac has no usable Xcode: {mac.Get("xcode-error")}. Install Xcode, then: sudo xcode-select -s /Applications/Xcode.app");
            yield break;
        }

        if (mac.Get("xcode-license") is not null)
        {
            yield return CheckResult.Failed(_area, "nobody accepted Xcode's license on the Mac. Read and accept it: sudo xcodebuild -license");
        }

        if (settings.IsForRealAppleWatch)
        {
            yield break;
        }

        var runtimes = mac.GetAll("runtime").Select(Version.Parse).Order().ToArray();
        var newest = runtimes.LastOrDefault();
        if (newest is null || newest < settings.MinimumWatchOSVersion)
        {
            var found = newest is null ? "no watchOS simulator" : $"watchOS {newest} as its newest simulator, and the app needs {settings.MinimumWatchOSVersion}";
            yield return CheckResult.Failed(_area, $"the Mac has {found}. Install one: xcodebuild -downloadPlatform watchOS");
        }
        else if (mac.Get("device-type") is null)
        {
            yield return CheckResult.Failed(_area, "Xcode has no Apple Watch Series (46mm) to make a simulator of. Name another simulator that is there with -p:WatchiousDevice=<name>.");
        }
        else
        {
            yield return CheckResult.Passed(_area, $"watchOS {newest} simulator");
        }
    }

    private IEnumerable<CheckResult> CheckSigning(MacDescription mac)
    {
        var identities = mac.GetAll("identity");
        if (identities.Count == 0)
        {
            yield return CheckResult.Failed(_area, "there is no certificate to sign with. Make one in Xcode: Settings > Accounts > your team > Manage Certificates > +", "020");
        }
        else if (settings.CodesignKey is not null && !identities.Any(identity => identity.Contains(settings.CodesignKey, StringComparison.OrdinalIgnoreCase)))
        {
            yield return CheckResult.Failed(_area, $"there is no certificate '{settings.CodesignKey}', which CodesignKey names. There are: {string.Join("; ", identities)}", "020");
        }
        else
        {
            yield return CheckResult.Passed(_area, settings.CodesignKey is null
                ? $"{identities.Count} certificates to sign with; CodesignKey picks one"
                : $"certificate {settings.CodesignKey}");
        }

        // A path, which the Mac's script doesn't look at: the build does, and says so.
        if (settings.CodesignProvision?.Contains('/') == true)
        {
            yield break;
        }

        var now = time.GetUtcNow();
        var profiles = mac.GetAll("profile").Select(ProvisioningProfile.Parse).OfType<ProvisioningProfile>().ToArray();
        var fitting = profiles.Where(profile => profile.IsFor(settings.BundleIdentifier)).ToArray();
        var chosen = settings.CodesignProvision is null ? fitting : [.. fitting.Where(profile => profile.Uuid == settings.CodesignProvision)];
        var valid = chosen.Where(profile => profile.Expires > now).ToArray();
        if (valid.Length > 0)
        {
            yield return CheckResult.Passed(_area, $"provisioning profile for {settings.BundleIdentifier}: {string.Join("; ", valid.Select(profile => $"{profile.Name} ({profile.Uuid})"))}");
            yield break;
        }

        var problem = chosen.Length > 0
            ? $"the provisioning profile '{chosen[0].Name}' for {settings.BundleIdentifier} expired on {chosen[0].Expires:yyyy-MM-dd}"
            : settings.CodesignProvision is null
                ? $"none of the {profiles.Length} installed provisioning profiles is for {settings.BundleIdentifier}"
                : $"the provisioning profile {settings.CodesignProvision}, which CodesignProvision names, isn't installed or isn't for {settings.BundleIdentifier}";
        yield return CheckResult.Failed(_area, $"{problem}. Make one (https://developer.apple.com/account/resources/profiles) and open it on the Mac.", "020");
    }

    private static string Quote(string? value)
    {
        return $"'{(value ?? string.Empty).Replace("'", "'\\''")}'";
    }

    /// <summary>Splits as a shell does, since the build hands the options to one: -i "C:\Users\me\my key".</summary>
    public static IReadOnlyList<string> SplitOptions(string? options)
    {
        var arguments = new List<string>();
        var current = new System.Text.StringBuilder();
        var hasArgument = false;
        char? quote = null;
        foreach (var character in options ?? string.Empty)
        {
            if (quote is null && (character is '"' or '\''))
            {
                quote = character;
                hasArgument = true;
            }
            else if (character == quote)
            {
                quote = null;
            }
            else if (quote is null && char.IsWhiteSpace(character))
            {
                if (hasArgument)
                {
                    arguments.Add(current.ToString());
                    current.Clear();
                    hasArgument = false;
                }
            }
            else
            {
                current.Append(character);
                hasArgument = true;
            }
        }

        if (hasArgument)
        {
            arguments.Add(current.ToString());
        }

        return arguments;
    }
}
