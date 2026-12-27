using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Shouldly;
using Watchious.Doctor;
using Watchious.Doctor.Signing;
using Xunit;

namespace Watchious.Core.Tests;

public sealed class SigningTests : IDisposable
{
    private const string App = "com.companyname.app.watchkitapp";
    private const string Phone = "com.companyname.app";
    private const string Widgets = "com.companyname.app.watchkitapp.Widgets";
    private const string Watch = "00008310-0000000000000001";
    private const string Mine = "1111111111111111111111111111111111111111";
    private const string Theirs = "2222222222222222222222222222222222222222";
    private const string Distribution = "3333333333333333333333333333333333333333";
    private const string HealthKit = "com.apple.developer.healthkit";

    private static readonly DateTimeOffset _now = new(2026, 11, 24, 18, 0, 0, TimeSpan.Zero);
    private static readonly SigningIdentity _developer = new(Mine, "Apple Development: Me (AAAAAAAAAA)");
    private static readonly SigningIdentity _distributor = new(Distribution, "Apple Distribution: My Company (TEAM123456)");

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-signing-").FullName;
    private readonly FakeMac _mac = new();
    private readonly StringWriter _output = new();

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void Pick_PrefersTheAppsOwnProfile_ThenTheLongerWildcard_ThenTheNewest()
    {
        // Arrange
        var everything = Profile("*", created: 9);
        var company = Profile("com.companyname.*", created: 8);
        var old = Profile(App, created: 1);
        var recent = Profile(App, created: 2);

        // Act
        var own = Pick(Request(), everything, old, recent, company);
        var wildcard = Pick(Request(), everything, company);

        // Assert
        own.Profile.ShouldBe(recent);
        own.Identity.ShouldBe(_developer);
        wildcard.Profile.ShouldBe(company);
    }

    [Fact]
    public void Pick_LeavesOutWhatTheWatchWouldRefuse()
    {
        // Arrange
        var good = Profile(App, created: 1);
        ProvisioningProfile[] refused =
        [
            Profile("com.companyname.app", created: 9),
            Profile(App, created: 9) with { Expires = _now.AddDays(-1) },
            Profile(App, created: 9) with { Devices = ["00008310-0000000000000002"] },
            Profile(App, created: 9) with { Certificates = [Theirs] },
            Profile(App, created: 9) with { Entitlements = ["application-identifier"] },
            Profile(App, created: 9) with { AllowsDebugging = false },
        ];

        // Act
        var choice = Pick(Request() with { Watch = Watch, Entitlements = [HealthKit] }, [.. refused, good]);

        // Assert
        choice.Profile.ShouldBe(good);
    }

    [Fact]
    public void Pick_NothingFits_NamesWhatTheClosestLack()
    {
        // Act
        var choice = Pick(
            Request() with { Watch = Watch, Entitlements = [HealthKit] },
            Profile("com.other", created: 9) with { Name = "Other" },
            Profile("*", created: 9) with { Name = "Wildcard", Entitlements = [], Devices = [] },
            Profile(App, created: 1) with { Name = "Old", Expires = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero) });

        // Assert
        choice.Problem.ShouldBe(
            $"no provisioning profile for {App} fits: 'Old' expired on 2026-01-02; "
            + $"'Wildcard' doesn't have the watch {Watch} and doesn't allow the entitlement {HealthKit}");
    }

    [Fact]
    public void Pick_NoProfileForTheApp_SaysSo()
    {
        // Act
        var choice = Pick(Request(), Profile(Phone, created: 1), Profile("com.other", created: 1));

        // Assert
        choice.Problem.ShouldBe($"none of the Mac's 2 provisioning profiles is for {App}");
    }

    [Theory]
    [InlineData("ABCD-1")]
    [InlineData("abcd-1")]
    [InlineData("My profile")]
    [InlineData("/profiles/mine.mobileprovision")]
    public void Pick_TakesTheNamedProfile_AlsoOneOfAnotherKind(string provision)
    {
        // Arrange
        var named = Profile(App, created: 1) with { Uuid = "ABCD-1", Name = "My profile", Path = "/profiles/mine.mobileprovision", AllowsDebugging = false };

        // Act
        var choice = Pick(Request() with { Provision = provision }, Profile(App, created: 9), named);

        // Assert
        choice.Profile.ShouldBe(named);
    }

    [Fact]
    public void Pick_NamedProfileThatDoesNotFit_SaysWhy()
    {
        // Act
        var wrongApp = Pick(Request() with { Provision = "Phone" }, Profile(Phone, created: 1) with { Name = "Phone" });
        var unknown = Pick(Request() with { Provision = "Gone" }, Profile(App, created: 1));

        // Assert
        wrongApp.Problem.ShouldBe($"the provisioning profile that CodesignProvision names can't sign {App}: 'Phone' is for {Phone}");
        unknown.Problem.ShouldBe("CodesignProvision 'Gone' is neither a .mobileprovision file nor the UUID or the name of an installed profile");
    }

    [Fact]
    public void Pick_TakesOnlyTheNamedCertificate()
    {
        // Arrange
        var both = Profile(App, created: 1) with { Certificates = [Distribution, Mine] };

        // Act
        var byName = Pick(Request() with { Key = "Apple Development: Me" }, both);
        var byFingerprint = Pick(Request() with { Key = Distribution }, both);
        var unknown = Pick(Request() with { Key = "Somebody" }, both);

        // Assert
        byName.Identity.ShouldBe(_developer);
        byFingerprint.Identity.ShouldBe(_distributor);
        unknown.Problem.ShouldBe($"the Mac has no certificate 'Somebody', which CodesignKey names. It has '{_developer.Name}', '{_distributor.Name}'");
    }

    [Fact]
    public void Pick_AdHoc_NeedsNoCertificate()
    {
        // Act
        var choice = SigningPicker.Pick(Request() with { Key = "-" }, new SigningDescription([], [Profile(App, created: 1)], null, []), _now);

        // Assert
        choice.Identity.ShouldBe(SigningIdentity.AdHoc);
    }

    [Fact]
    public async Task Sign_WritesTheChoice_AndTellsIt()
    {
        // Arrange
        _mac.Descriptions.Enqueue(Describe([_developer], [Profile(App, created: 1) with { Name = "Mine" }]));

        // Act
        var result = await SignAsync(Settings());

        // Assert
        result.Lines.ShouldBe(["profile=/profiles/1.mobileprovision", $"identity={Mine}", "container-profile=", "problem="]);
        _output.ToString().ShouldContain($"Watchious: signing {App} with the profile 'Mine' (UUID-1) and '{_developer.Name}' ({Mine})");
        _mac.Started.ShouldHaveSingleItem().Arguments.ShouldBe(["describe-signing.py", "--watch", "My watch"]);
    }

    [Fact]
    public async Task Sign_WithoutPermission_LeavesTheDeveloperAccountAlone()
    {
        // Arrange
        _mac.Descriptions.Enqueue(Describe([_developer], []));

        // Act
        var result = await SignAsync(Settings());

        // Assert
        result.Problem.ShouldNotBeNull().ShouldStartWith("the Mac has no provisioning profile. Let Xcode make what is missing with WatchiousAutomaticProvisioning=true");
        _mac.Started.ShouldAllBe(command => command.FileName == "python3");
    }

    [Fact]
    public async Task Sign_LetsXcodeMakeAProfile_ForTheOnlyTeam()
    {
        // Arrange
        var certificate = Certificate("TEAM123456");
        _mac.Descriptions.Enqueue(Describe([_developer with { Certificate = certificate }], []));
        _mac.Descriptions.Enqueue(Describe([_developer with { Certificate = certificate }], [Profile(App, created: 1)]));

        // Act
        var result = await SignAsync(Settings() with { IsProvisioningAllowed = true, KeyPath = "/key.p8", KeyId = "KEY", KeyIssuer = "ISSUER" });

        // Assert
        result.Problem.ShouldBeNull();
        result.Profile.ShouldBe("/profiles/1.mobileprovision");
        _mac.Started.Single(command => command.FileName == "bash").Arguments
            .ShouldBe(["create-provisioning-profile.sh", _folder, App, "TEAM123456", "27.0", string.Empty, Watch, "/key.p8", "KEY", "ISSUER"]);
    }

    [Fact]
    public async Task Sign_SeveralTeams_AsksForOne()
    {
        // Arrange
        _mac.Descriptions.Enqueue(Describe([_developer with { Certificate = Certificate("TEAM123456") }, _developer with { Fingerprint = Theirs, Certificate = Certificate("TEAM654321") }], []));

        // Act
        var result = await SignAsync(Settings() with { IsProvisioningAllowed = true });

        // Assert
        result.Problem.ShouldNotBeNull().ShouldEndWith("set WatchiousDevelopmentTeam to its identifier. The Mac has certificates of TEAM123456, TEAM654321.");
        _mac.Started.ShouldAllBe(command => command.FileName == "python3");
    }

    [Fact]
    public async Task Sign_XcodeFails_SaysWhatItSaid()
    {
        // Arrange
        _mac.Descriptions.Enqueue(Describe([_developer], []));
        _mac.Descriptions.Enqueue(Describe([_developer], []));
        _mac.Xcode = new CommandResult(65, "App.xcodeproj: error: No Accounts: Add a new account in Accounts settings.\n** BUILD FAILED **\n", string.Empty);

        // Act
        var result = await SignAsync(Settings() with { IsProvisioningAllowed = true, Team = "TEAM123456" });

        // Assert
        result.Problem.ShouldNotBeNull().ShouldStartWith("the Mac has no provisioning profile. Xcode couldn't make one: No Accounts: Add a new account in Accounts settings. Sign in to your Apple account in Xcode");
        result.Problem.ShouldNotContain("make a profile");
    }

    [Fact]
    public async Task Sign_XcodeMakesNothingThatFits_SaysSo()
    {
        // Arrange
        var other = Profile(App, created: 1) with { Name = "New", Devices = [] };
        _mac.Descriptions.Enqueue(Describe([_developer], []));
        _mac.Descriptions.Enqueue(Describe([_developer], [other]));

        // Act
        var result = await SignAsync(Settings() with { IsProvisioningAllowed = true, Team = "TEAM123456" });

        // Assert
        result.Problem.ShouldBe($"no provisioning profile for {App} fits: 'New' doesn't have the watch {Watch}. Xcode made no profile that fits either.");
    }

    [Fact]
    public async Task Sign_AppStorePackage_FindsBothProfiles_OfOneCertificate()
    {
        // Arrange
        var store = Profile(App, created: 1) with { AllowsDebugging = false, Devices = [], Certificates = [Distribution] };
        _mac.Descriptions.Enqueue(Describe([_developer, _distributor], [Profile(App, created: 9), store, Profile(Phone, created: 9), store with { ApplicationIdentifier = $"TEAM123456.{Phone}", Path = "/phone" }]));

        // Act
        var result = await SignAsync(Settings() with { ContainerBundleIdentifier = Phone });

        // Assert
        result.Lines.ShouldBe(new SigningResult("/profiles/1.mobileprovision", Distribution, "/phone", null).Lines);
    }

    [Fact]
    public async Task Sign_AppStorePackageWithoutTheSecondProfile_NamesIt_AndDoesNotAskXcode()
    {
        // Arrange
        var store = Profile(App, created: 1) with { AllowsDebugging = false, Devices = [], Certificates = [Distribution] };
        _mac.Descriptions.Enqueue(Describe([_distributor], [store]));

        // Act
        var result = await SignAsync(Settings() with { ContainerBundleIdentifier = Phone, IsProvisioningAllowed = true });

        // Assert
        result.Profile.ShouldBeNull();
        result.Problem.ShouldNotBeNull().ShouldContain($"An App Store package needs a second App Store profile, for the iPhone stub around the watch app, {Phone}");
        _mac.Started.ShouldHaveSingleItem();
    }

    [Fact]
    public async Task Sign_InsideAnIPhoneApp_TakesAProfileOfTheSameKind()
    {
        // Arrange
        var store = Profile(App, created: 1) with { AllowsDebugging = false, Devices = [], Certificates = [Distribution] };
        var phone = store with { ApplicationIdentifier = $"TEAM123456.{Phone}", Uuid = "PHONE", Path = "/phone" };
        _mac.Descriptions.Enqueue(Describe([_developer, _distributor], [Profile(App, created: 9), store, phone]));

        // Act
        var result = await SignAsync(Settings() with { CompanionProvision = "PHONE" });

        // Assert
        result.Lines.ShouldBe(new SigningResult(store.Path, Distribution, null, null).Lines);
    }

    [Fact]
    public async Task Sign_Extension_GetsAProfileOfItsOwn_OfTheAppsKindAndCertificate()
    {
        // Arrange
        var store = Profile(App, created: 1) with { AllowsDebugging = false, Devices = [], Certificates = [Distribution] };
        var widgets = store with { ApplicationIdentifier = $"TEAM123456.{Widgets}", Path = "/widgets" };
        var phone = store with { ApplicationIdentifier = $"TEAM123456.{Phone}", Path = "/phone" };
        _mac.Descriptions.Enqueue(Describe([_developer, _distributor], [Profile(App, created: 9), store, Profile(Widgets, created: 9), widgets, phone]));

        // Act
        var result = await SignAsync(Settings() with { ContainerBundleIdentifier = Phone, Extensions = [new(Widgets, null, "/widgets.entitlements")] });

        // Assert
        result.Lines.ShouldBe(["profile=/profiles/1.mobileprovision", $"identity={Distribution}", "container-profile=/phone", $"extension-profile={Widgets}\t/widgets", "problem="]);
        _mac.Started.ShouldHaveSingleItem().Arguments.ShouldBe(["describe-signing.py", "--watch", "My watch", "--entitlements", "/widgets.entitlements"]);
    }

    [Fact]
    public async Task Sign_ExtensionWithoutAProfileThatFits_SaysSo()
    {
        // Arrange
        _mac.Descriptions.Enqueue(Describe([_developer], [Profile(App, created: 1), Profile(Widgets, created: 2)], extensionEntitlement: "com.apple.security.application-groups"));

        // Act
        var result = await SignAsync(Settings() with { Extensions = [new(Widgets, null, "/widgets.entitlements")] });

        // Assert
        result.Profile.ShouldBeNull();
        result.Problem.ShouldNotBeNull().ShouldStartWith($"no provisioning profile for {Widgets} fits: 'Profile 2' doesn't allow the entitlement com.apple.security.application-groups. Let Xcode make");
        result.Problem.ShouldEndWith("An extension of a watch app needs an App ID and a profile of its own.");
    }

    [Fact]
    public async Task Sign_LetsXcodeMakeAnExtensionsProfile()
    {
        // Arrange
        _mac.Descriptions.Enqueue(Describe([_developer], [Profile(App, created: 1)]));
        _mac.Descriptions.Enqueue(Describe([_developer], [Profile(App, created: 1), Profile(Widgets, created: 2)]));

        // Act
        var result = await SignAsync(Settings() with { IsProvisioningAllowed = true, Team = "TEAM123456", Extensions = [new(Widgets, null, "/widgets.entitlements")] });

        // Assert
        result.ExtensionProfiles.ShouldBe([new(Widgets, "/profiles/2.mobileprovision")]);
        _mac.Started.Single(command => command.FileName == "bash").Arguments
            .ShouldBe(["create-provisioning-profile.sh", _folder, Widgets, "TEAM123456", "27.0", "/widgets.entitlements", Watch]);
    }

    [Fact]
    public void Settings_ReadsTheExtensions()
    {
        // Arrange
        var path = Path.Combine(_folder, "signing.settings");
        File.WriteAllLines(path,
        [
            $"bundle-identifier={App}", "describe-script=d", "provisioning-script=p", "work-directory=w", "result=r",
            $"extension={Widgets}\tMy profile\t/widgets.entitlements", $"extension={App}.Other\t\t",
        ]);

        // Act
        var settings = SigningSettings.Read(path);

        // Assert
        settings.Extensions.ShouldBe([new(Widgets, "My profile", "/widgets.entitlements"), new($"{App}.Other", null, null)]);
    }

    private static SigningChoice Pick(SigningRequest request, params ProvisioningProfile[] profiles)
    {
        return SigningPicker.Pick(request, new SigningDescription([_developer, _distributor], profiles, null, []), _now);
    }

    private static SigningRequest Request()
    {
        return new SigningRequest { BundleIdentifier = App };
    }

    private static ProvisioningProfile Profile(string bundleIdentifier, int created)
    {
        return new ProvisioningProfile
        {
            Path = $"/profiles/{created}.mobileprovision",
            Uuid = $"UUID-{created}",
            Name = $"Profile {created}",
            Prefix = "TEAM123456",
            ApplicationIdentifier = $"TEAM123456.{bundleIdentifier}",
            Created = _now.AddDays(created - 100),
            Expires = _now.AddDays(100),
            AllowsDebugging = true,
            Devices = [Watch],
            Certificates = [Mine],
            Entitlements = ["application-identifier", HealthKit],
        };
    }

    private static string Certificate(string team)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"OID.0.9.2342.19200300.100.1.1=X, CN=Apple Development: Me (AAAAAAAAAA), OU={team}, O=Me, C=US", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var certificate = request.CreateSelfSigned(_now, _now.AddDays(1));
        return Convert.ToBase64String(certificate.RawData);
    }

    private static string Describe(SigningIdentity[] identities, ProvisioningProfile[] profiles, string extensionEntitlement = "application-identifier")
    {
        var lines = identities.Select(identity => $"identity={JsonText.Serialize(identity)}")
            .Concat(profiles.Select(profile => $"profile={JsonText.Serialize(profile)}"))
            .Append($"watch=\"{Watch}\"")
            .Append("entitlements={\"path\":\"/app.entitlements\",\"keys\":[\"application-identifier\"]}")
            .Append($"entitlements={{\"path\":\"/widgets.entitlements\",\"keys\":[\"{extensionEntitlement}\"]}}");
        return string.Join('\n', lines);
    }

    private SigningSettings Settings()
    {
        return new SigningSettings
        {
            BundleIdentifier = App,
            Watch = "My watch",
            MinimumWatchOSVersion = "27.0",
            DescribeScript = "describe-signing.py",
            ProvisioningScript = "create-provisioning-profile.sh",
            WorkDirectory = _folder,
            Result = Path.Combine(_folder, "signing.txt"),
        };
    }

    private Task<SigningResult> SignAsync(SigningSettings settings)
    {
        return new SigningCommand(_mac, settings, new ManualClock(), _output).RunAsync();
    }

    private static class JsonText
    {
        private static readonly System.Text.Json.JsonSerializerOptions _options = new(System.Text.Json.JsonSerializerDefaults.Web);

        public static string Serialize<T>(T value)
        {
            return System.Text.Json.JsonSerializer.Serialize(value, _options);
        }
    }

    private sealed class FakeMac : ICommandRunner
    {
        public List<Command> Started { get; } = [];

        public Queue<string> Descriptions { get; } = [];

        public CommandResult Xcode { get; set; } = new(0, string.Empty, string.Empty);

        public Task<CommandResult> RunAsync(Command command, TimeSpan timeout)
        {
            Started.Add(command);
            return Task.FromResult(command.FileName == "python3" ? new CommandResult(0, Descriptions.Dequeue(), string.Empty) : Xcode);
        }
    }
}
