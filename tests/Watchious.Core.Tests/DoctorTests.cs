using System.IO.Pipes;
using System.Text.Json;
using Shouldly;
using Watchious.Doctor;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class DoctorTests : IDisposable
{
    private const string Mac = "me@my-mac";
    private const string BundleIdentifier = "com.companyname.app.watchkitapp";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-doctor-").FullName;
    private readonly FakeCommands _commands = new();

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task EverythingThere_NothingFails()
    {
        // Arrange
        _commands.Mac = DescribeMac();

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        results.ShouldAllBe(result => result.Outcome == CheckOutcome.Passed);
        results.Select(result => result.Area).Distinct().ShouldBe([".NET", "Wear OS", $"watchOS, on {Mac}"]);
    }

    [Fact]
    public async Task NoAndroidWorkload_NamesTheCommand_AndStillChecksTheMac()
    {
        // Arrange
        _commands.MissingAndroidPacks = ["Microsoft.Android.Sdk.net10"];
        _commands.Mac = DescribeMac();

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        var failure = results.Where(result => result.Outcome == CheckOutcome.Failed).ShouldHaveSingleItem();
        failure.Text.ShouldEndWith("dotnet workload install android");
        results.ShouldContain(result => result.Text == "watchOS 27.2 simulator");
    }

    [Fact]
    public async Task AnOlderSdkThanTheAppsDotNet_Fails()
    {
        // Act
        var results = await CheckAsync(Settings() with { TargetFrameworks = ["net11.0-android", "net11.0"] });

        // Assert
        results[0].Outcome.ShouldBe(CheckOutcome.Failed);
        results[0].Text.ShouldStartWith("the app targets .NET 11, and this is .NET SDK 10.0.404.");
    }

    [Fact]
    public async Task GlobalJsonAboveTheProject_IsNamed()
    {
        // Arrange
        var path = Path.Combine(_folder, "global.json");
        await File.WriteAllTextAsync(path, """{ "sdk": { "version": "10.0.400", "rollForward": "latestFeature" } }""", TestContext.Current.CancellationToken);

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        results[0].Text.ShouldBe($".NET SDK 10.0.404, which {path} asks for (10.0.400)");
    }

    [Fact]
    public async Task NoJdkAndNoAndroidSdk_BothFail()
    {
        // Arrange
        _commands.Jdk = "";
        _commands.AndroidSdk = "";

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        var failures = results.Where(result => result.Area == "Wear OS" && result.Outcome == CheckOutcome.Failed).ToArray();
        failures.Length.ShouldBe(2);
        failures[0].Text.ShouldStartWith("there is no JDK");
        failures[1].Text.ShouldStartWith("there is no Android SDK");
        failures[1].Text.ShouldContain("dotnet build -t:InstallAndroidDependencies -f net10.0-android");
    }

    [Fact]
    public async Task NoAndroidSdk_StillFindsTheJdk()
    {
        // Arrange
        _commands.AndroidSdk = "";

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        results.ShouldContain(result => result.Outcome == CheckOutcome.Passed && result.Text.StartsWith("JDK 21.0.8 "));
        results.ShouldContain(result => result.Outcome == CheckOutcome.Failed && result.Text.StartsWith("there is no Android SDK"));
    }

    [Fact]
    public async Task AnOldJdk_Fails()
    {
        // Arrange
        _commands.Jdk = Jdk("11.0.16.1");

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        results.ShouldContain(result => result.Outcome == CheckOutcome.Failed && result.Text.Contains("is 11.0.16.1, and .NET for Android needs 17 or newer."));
    }

    [Fact]
    public async Task MSBuildFails_DoesNotSayThatTheToolsAreMissing()
    {
        // Arrange
        _commands.ToolsError = "App.csproj : error NETSDK1004: Assets file not found.";

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        var failure = results.Where(result => result.Area == "Wear OS" && result.Outcome == CheckOutcome.Failed).ShouldHaveSingleItem();
        failure.Text.ShouldStartWith(".NET for Android can't look for the JDK and the Android SDK");
        failure.Text.ShouldContain("NETSDK1004");
    }

    [Fact]
    public async Task MissingAndroidPlatform_IsNamed()
    {
        // Arrange
        Directory.Delete(Path.Combine(AndroidSdk(), "platforms", "android-36"));

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        results.ShouldContain(result => result.Outcome == CheckOutcome.Failed && result.Text.Contains("has no platforms/android-36."));
    }

    [Fact]
    public async Task DevicesOfAdb_AreTold()
    {
        // Arrange
        _commands.Devices = "List of devices attached\nemulator-5554\tdevice\nRFC123\tunauthorized\n\n";

        // Act
        var results = await CheckAsync(Settings());

        // Assert
        results.ShouldContain(result => result.Outcome == CheckOutcome.Note && result.Text.Contains("RFC123, which is unauthorized. Allow this computer"));
        results.ShouldContain(result => result.Outcome == CheckOutcome.Passed && result.Text == "adb sees emulator-5554");
    }

    [Fact]
    public async Task ServerOfAdb_IsStartedAsOneThatKeepsRunning()
    {
        // Act
        await CheckAsync(Settings());

        // Assert
        var adb = _commands.Started.Where(command => Path.GetFileNameWithoutExtension(command.FileName) == "adb").ToArray();
        adb.Select(command => command.Arguments.ShouldHaveSingleItem()).ShouldBe(["start-server", "devices"]);
        adb.Select(command => command.LeavesServerRunning).ShouldBe([true, false]);
    }

    [Fact]
    public async Task ProgramThatIsLeftRunning_DoesNotHoldOnToOutput()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows gives a child process handles that it isn't told about.");

        // Arrange
        using var output = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        var server = new Command("cmd.exe", ["/c", "start /b ping -n 8 127.0.0.1"], LeavesServerRunning: true);

        // Act
        var result = await new CommandRunner().RunAsync(server, TimeSpan.FromSeconds(20));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        output.DisposeLocalCopyOfClientHandle();
        using var beforePingEnds = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        beforePingEnds.CancelAfter(TimeSpan.FromSeconds(4));
        (await output.ReadAsync(new byte[1], beforePingEnds.Token)).ShouldBe(0);
    }

    [Fact]
    public async Task WithoutAMac_WatchOSIsNotChecked()
    {
        // Act
        var results = await CheckAsync(Settings() with { TargetFrameworks = ["net10.0-android", "net10.0"] });

        // Assert
        results[^1].Outcome.ShouldBe(CheckOutcome.Note);
        results[^1].Text.ShouldContain("-p:WatchiousRemoteMac=user@host");
    }

    [Theory]
    [InlineData("me@my-mac: Permission denied (publickey,password).", "refuses the login of me@my-mac")]
    [InlineData("Host key verification failed.", "doesn't know the Mac's host key")]
    [InlineData("ssh: connect to host my-mac port 22: Connection timed out", "ssh can't reach me@my-mac")]
    public async Task UnreachableMac_SaysWhy(string error, string text)
    {
        // Arrange
        _commands.MacError = error;

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        results[^1].Outcome.ShouldBe(CheckOutcome.Failed);
        results[^1].Text.ShouldContain(text);
    }

    [Fact]
    public async Task NewerSdkWithATooOldDotNetForIOS_NamesEveryWayOut()
    {
        // Arrange
        _commands.Mac = DescribeMac(sdk: "11.0.100", iosPlatform: "26.0", iosSdk: "26.0.11017", askedXcode: "26.0");

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        var failure = results.Single(result => result.Code == "011");
        failure.Text.ShouldContain("dotnet workload update");
        failure.Text.ShouldContain("dotnet new globaljson --sdk-version 10.0.404 --roll-forward latestFeature");
        failure.Text.ShouldContain("change net10.0-watchos to net11.0-watchos");
        results.Count(result => result.Outcome == CheckOutcome.Failed).ShouldBe(1);
    }

    [Fact]
    public async Task UntestedDotNetForIOS_IsANote()
    {
        // Arrange
        _commands.Mac = DescribeMac(iosPlatform: "27.3", iosSdk: "27.3.10074", askedXcode: "27.3", xcode: "27.3");

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        results.ShouldNotContain(result => result.Outcome == CheckOutcome.Failed);
        results.ShouldContain(result => result.Outcome == CheckOutcome.Note && result.Text.Contains("WATCHIOUS003"));
    }

    [Fact]
    public async Task AnotherXcodeThanDotNetForIOSAsksFor_Fails()
    {
        // Arrange
        _commands.Mac = DescribeMac(xcode: "27.3.1");

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        results.ShouldContain(result => result.Outcome == CheckOutcome.Failed && result.Text.StartsWith("this .NET for iOS needs Xcode 27.2, and the Mac uses Xcode 27.3.1."));
    }

    [Theory]
    [InlineData("", "the Mac has no watchOS simulator.")]
    [InlineData("26.5", "the Mac has watchOS 26.5 as its newest simulator, and the app needs 27.0.")]
    public async Task NoFittingSimulator_NamesTheDownload(string runtime, string text)
    {
        // Arrange
        _commands.Mac = DescribeMac(runtime: runtime);

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac });

        // Assert
        var failure = results.Where(result => result.Outcome == CheckOutcome.Failed).ShouldHaveSingleItem();
        failure.Text.ShouldStartWith(text);
        failure.Text.ShouldEndWith("xcodebuild -downloadPlatform watchOS");
    }

    [Theory]
    [InlineData(BundleIdentifier, "2027-06-01", CheckOutcome.Passed, "provisioning profile 'Watch' and certificate 'Apple Development: Me (TEAM123456)' for")]
    [InlineData("*", "2027-06-01", CheckOutcome.Passed, "provisioning profile 'Watch'")]
    [InlineData(BundleIdentifier, "2026-11-01", CheckOutcome.Failed, "expired on 2026-11-01. Let Xcode make what is missing")]
    [InlineData("com.other.app", "2027-06-01", CheckOutcome.Failed, "none of the Mac's 1 provisioning profiles")]
    public async Task ForARealAppleWatch_LooksForAProfile(string app, string expires, CheckOutcome outcome, string text)
    {
        // Arrange
        _commands.Mac = DescribeMac() + $$"""
            identity={"fingerprint":"0123","name":"Apple Development: Me (TEAM123456)"}
            profile={"path":"/a","uuid":"A1","name":"Watch","applicationIdentifier":"TEAM123456.{{app}}","prefix":"TEAM123456","expires":"{{expires}}T00:00:00Z","allowsDebugging":true,"devices":[],"certificates":["0123"],"entitlements":[]}

            """;

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac, RuntimeIdentifier = "ios-arm64" });

        // Assert
        results[^1].Outcome.ShouldBe(outcome);
        results[^1].Text.ShouldContain(text);
        results[^1].Code.ShouldBe(outcome == CheckOutcome.Failed ? "020" : CheckResult.DoctorCode);
    }

    [Fact]
    public async Task ForARealAppleWatch_NamesTheEntitlementsThatTheProfileLacks()
    {
        // Arrange
        _commands.Mac = DescribeMac() + """
            identity={"fingerprint":"0123","name":"Apple Development: Me (TEAM123456)"}
            profile={"path":"/a","uuid":"A1","name":"Watch","applicationIdentifier":"TEAM123456.*","prefix":"TEAM123456","expires":"2027-06-01T00:00:00Z","allowsDebugging":true,"devices":[],"certificates":["0123"],"entitlements":["application-identifier"]}

            """;

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac, RuntimeIdentifier = "ios-arm64", Entitlements = ["com.apple.developer.healthkit"] });

        // Assert
        results[^1].Outcome.ShouldBe(CheckOutcome.Failed);
        results[^1].Text.ShouldContain("'Watch' doesn't allow the entitlement com.apple.developer.healthkit");
    }

    [Fact]
    public async Task ForARealAppleWatch_LooksForAProfileOfEachExtension()
    {
        // Arrange
        _commands.Mac = DescribeMac() + $$"""
            identity={"fingerprint":"0123","name":"Apple Development: Me (TEAM123456)"}
            profile={"path":"/a","uuid":"A1","name":"Watch","applicationIdentifier":"TEAM123456.{{BundleIdentifier}}","prefix":"TEAM123456","expires":"2027-06-01T00:00:00Z","allowsDebugging":true,"devices":[],"certificates":["0123"],"entitlements":[]}
            profile={"path":"/profiles/b","uuid":"B1","name":"Widgets","applicationIdentifier":"TEAM123456.{{BundleIdentifier}}.Widgets","prefix":"TEAM123456","expires":"2027-06-01T00:00:00Z","allowsDebugging":true,"devices":[],"certificates":["0123"],"entitlements":[]}

            """;

        // Act
        var results = await CheckAsync(Settings() with
        {
            RemoteMac = Mac,
            RuntimeIdentifier = "ios-arm64",
            Extensions = [new($"{BundleIdentifier}.Widgets", "/profiles/b", null), new($"{BundleIdentifier}.Other", null, null)],
        });

        // Assert
        results[^3].Text.ShouldStartWith("provisioning profile 'Watch'");
        results[^2].Text.ShouldStartWith("provisioning profile 'Widgets'");
        results[^1].Outcome.ShouldBe(CheckOutcome.Failed);
        results[^1].Text.ShouldStartWith($"none of the Mac's 2 provisioning profiles is for {BundleIdentifier}.Other");
        _commands.Started.Single(command => command.FileName == "ssh").Input.ShouldNotBeNull().ShouldContain("WATCHIOUS_PROFILES='/profiles/b'\n");
    }

    [Fact]
    public async Task ForAnAppleWatchThatTheMacDoesNotKnow_Fails()
    {
        // Arrange
        _commands.Mac = DescribeMac() + "watch=null\n";

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac, RuntimeIdentifier = "ios-arm64", Watch = "My watch" });

        // Assert
        results[^1].Outcome.ShouldBe(CheckOutcome.Failed);
        results[^1].Text.ShouldStartWith("the Mac knows no Apple Watch 'My watch'");
    }

    [Theory]
    [InlineData(false, CheckOutcome.Failed)]
    [InlineData(true, CheckOutcome.Note)]
    public async Task ForARealAppleWatch_WithoutACertificate_FailsUnlessXcodeMakesOne(bool isProvisioningAllowed, CheckOutcome outcome)
    {
        // Arrange
        _commands.Mac = DescribeMac();

        // Act
        var results = await CheckAsync(Settings() with { RemoteMac = Mac, RuntimeIdentifier = "ios-arm64", IsProvisioningAllowed = isProvisioningAllowed });

        // Assert
        results[^1].Outcome.ShouldBe(outcome);
        results[^1].Text.ShouldStartWith("the Mac has no certificate to sign with.");
    }

    [Fact]
    public async Task TheMac_GetsTheGlobalJsonAndTheSshOptions()
    {
        // Arrange
        await File.WriteAllTextAsync(Path.Combine(_folder, "global.json"), """{ "sdk": { "version": "10.0.404" }, "note": "it's" }""", TestContext.Current.CancellationToken);
        _commands.Mac = DescribeMac();

        // Act
        await CheckAsync(Settings() with { RemoteMac = Mac, RemoteSshOptions = """-i "C:\my keys\mac" -p 2222""" });

        // Assert
        var ssh = _commands.Started.Single(command => command.FileName == "ssh");
        ssh.Arguments.ShouldBe(["-o", "BatchMode=yes", "-o", "ConnectTimeout=15", "-i", @"C:\my keys\mac", "-p", "2222", Mac, "tr -d '\\r' | bash -s"]);
        ssh.Input!.ShouldContain("""WATCHIOUS_GLOBAL_JSON='{ "sdk": { "version": "10.0.404" }, "note": "it'\''s" }'""");
        ssh.Input!.ShouldNotContain("\r");
    }

    private Task<CheckResult[]> CheckAsync(DoctorSettings settings)
    {
        _commands.AndroidSdk ??= AndroidSdk();
        _commands.Jdk ??= Jdk("21.0.8");
        return new EnvironmentDoctor(_commands, settings, isMac: false, new ManualClock()).CheckAsync().ToArrayAsync(TestContext.Current.CancellationToken).AsTask();
    }

    private DoctorSettings Settings()
    {
        return new DoctorSettings
        {
            Project = Path.Combine(_folder, "App.csproj"),
            TargetFrameworks = ["net10.0-android", "net10.0-watchos", "net10.0"],
            BundleIdentifier = BundleIdentifier,
            MinimumWatchOSVersion = new Version(27, 0),
            TestedIOSSdkVersions = ["27.2.10000"],
            MacScript = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "tools", "describe-mac.sh"),
            SigningScript = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "tools", "describe-signing.py"),
        };
    }

    private string AndroidSdk()
    {
        var sdk = Path.Combine(_folder, "android-sdk");
        foreach (var part in new[] { "platforms/android-36", "build-tools/36.0.0", "platform-tools" })
        {
            Directory.CreateDirectory(Path.Combine(sdk, part));
        }

        File.WriteAllText(Path.Combine(sdk, "platform-tools", OperatingSystem.IsWindows() ? "adb.exe" : "adb"), string.Empty);
        _commands.AndroidSdk = sdk;
        return sdk;
    }

    private string Jdk(string version)
    {
        var jdk = Directory.CreateDirectory(Path.Combine(_folder, "jdk")).FullName;
        File.WriteAllText(Path.Combine(jdk, "release"), $"IMPLEMENTOR=\"Microsoft\"\nJAVA_VERSION=\"{version}\"\n");
        return jdk;
    }

    private static string DescribeMac(
        string sdk = "10.0.404",
        string iosPlatform = "27.2",
        string iosSdk = "27.2.10000",
        string askedXcode = "27.2",
        string xcode = "27.2",
        string runtime = "27.2")
    {
        var ios = FakeCommands.Answer(new() { ["TargetPlatformVersion"] = iosPlatform, ["_ShortPackageVersion"] = iosSdk, ["RecommendedXcodeVersion"] = askedXcode }, new() { ["MissingWorkloadPack"] = [] });
        return $"""
            macos=27.1
            dotnet=/Users/me/.dotnet/dotnet
            sdk={sdk}
            workload-set={sdk}
            ios={ios}
            android={FakeCommands.Answer([], new() { ["MissingWorkloadPack"] = [] })}
            xcode={xcode}
            runtime={runtime}
            device-type=Apple-Watch-Series-12-46mm
            done=true

            """;
    }

    private sealed class FakeCommands : ICommandRunner
    {
        public List<Command> Started { get; } = [];

        public string[] MissingAndroidPacks { get; set; } = [];

        public string? AndroidSdk { get; set; }

        public string? Jdk { get; set; }

        public string Devices { get; set; } = "List of devices attached\nemulator-5554\tdevice\n";

        public string Mac { get; set; } = string.Empty;

        public string? MacError { get; set; }

        public string? ToolsError { get; set; }

        public Task<CommandResult> RunAsync(Command command, TimeSpan timeout)
        {
            Started.Add(command);
            var result = command.FileName switch
            {
                "ssh" when MacError is not null => new CommandResult(255, string.Empty, MacError),
                "ssh" => new CommandResult(0, Mac, string.Empty),
                "dotnet" when IsForTools(command) && ToolsError is not null => new CommandResult(1, AnswerDotNet(command.Arguments), ToolsError),
                "dotnet" => new CommandResult(0, AnswerDotNet(command.Arguments), string.Empty),
                _ => new CommandResult(0, Devices, string.Empty),
            };
            return Task.FromResult(result);
        }

        private static bool IsForTools(Command command)
        {
            return command.Arguments.Any(argument => argument.StartsWith("-t:", StringComparison.Ordinal));
        }

        public static string Answer(Dictionary<string, string> properties, Dictionary<string, string[]> items)
        {
            return JsonSerializer.Serialize(new
            {
                Properties = properties,
                Items = items.ToDictionary(item => item.Key, item => item.Value.Select(identity => new { Identity = identity })),
            });
        }

        private string AnswerDotNet(IReadOnlyList<string> arguments)
        {
            if (arguments[0] != "msbuild")
            {
                return "10.0.404\n";
            }

            var isForTools = arguments.Any(argument => argument.StartsWith("-t:", StringComparison.Ordinal));
            if (!isForTools)
            {
                return Answer([], new() { ["MissingWorkloadPack"] = MissingAndroidPacks });
            }

            // .NET for Android stops at a missing Android SDK, so it doesn't name the JDK either.
            var named = arguments.Single(argument => argument.StartsWith("-p:AndroidSdkDirectory=", StringComparison.Ordinal)).Split('=')[1];
            var androidSdk = named.Length > 0 ? named : AndroidSdk!;
            return Answer(
                new()
                {
                    ["_AndroidSdkDirectory"] = androidSdk,
                    ["_JavaSdkDirectory"] = androidSdk.Length > 0 ? Jdk! : string.Empty,
                    ["MinimumSupportedJavaVersion"] = "17.0",
                },
                new() { ["AndroidDependency"] = ["platforms/android-36", "build-tools/36.0.0", "platform-tools", "cmdline-tools/19.0"] });
        }
    }
}
