using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.Audio;
using Watchious.Authentication;
using Watchious.Bluetooth;
using Watchious.Controls;
using Watchious.Controls.Maps;
using Watchious.Essentials;
using Watchious.FoundationModels;
using Watchious.Push;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warning for a service that the app uses without the usage description, permission or entitlement it needs.
public class DeclarationAnalyzerTests
{
    private const string LocationPage = "public class MapPage { [Inject] public IGeolocation Geolocation { get; set; } }";

    [Theory]
    [InlineData("watchOS")]
    [InlineData("Wear OS")]
    public async Task LocationWithoutItsDeclaration_Warns(string platform)
    {
        // Act
        var diagnostics = await AnalyzeAsync(LocationPage, platform);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS013");
        diagnostic.Location.IsInSource.ShouldBeTrue();
        diagnostic.GetMessage().ShouldBe($"IGeolocation doesn't work on {platform} until the app's project has <WatchiousUsageDescription Include=\"Location\" Text=\"...\" />");
    }

    [Theory]
    [InlineData("watchOS", "ITSAppUsesNonExemptEncryption,NSLocationWhenInUseUsageDescription")]
    [InlineData("Wear OS", "android.permission.ACCESS_COARSE_LOCATION")]
    public async Task LocationWithItsDeclaration_IsFine(string platform, string declarations)
    {
        // Act
        var diagnostics = await AnalyzeAsync(LocationPage, platform, declarations);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task PermissionDeclaredWithAnAttribute_IsFine()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            LocationPage,
            "Wear OS",
            assemblyAttributes: "[assembly: Android.App.UsesPermission(\"android.permission.ACCESS_FINE_LOCATION\")]",
            otherTypes: "namespace Android.App { public class UsesPermissionAttribute(string name) : System.Attribute { public string Name => name; } }");

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("ICompass")]
    [InlineData("IBarometer")]
    [InlineData("IAltimeter")]
    [InlineData("IPushNotifications")]
    public async Task ServiceThatOnlyWatchOSAsksAbout_WarnsOnlyThere(string service)
    {
        // Act
        var onWatchOS = await AnalyzeAsync($"public class Page({service} service) {{ }}", "watchOS");
        var onWearOS = await AnalyzeAsync($"public class Page({service} service) {{ }}", "Wear OS");

        // Assert
        onWatchOS.ShouldHaveSingleItem().GetMessage().ShouldStartWith(service);
        onWearOS.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("watchOS", "NSLocationWhenInUseUsageDescription")]
    [InlineData("Wear OS", "android.permission.ACCESS_FINE_LOCATION")]
    public async Task LocationInTheBackground_NeedsItsProperty(string platform, string location)
    {
        // Arrange
        const string page = "public class WalkPage(IGeolocation geolocation) { public void Start() => geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { Background = new BackgroundListening() }); }";

        // Act
        var undeclared = await AnalyzeAsync(page, platform, location);
        var declared = await AnalyzeAsync(page, platform, $"{location},WatchiousBackgroundLocation");

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"BackgroundListening doesn't work on {platform} until the app's project has <WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>");
        declared.ShouldBeEmpty();
    }

    [Fact]
    public async Task LibraryThatFindsThePosition_NeedsNoPropertyForTheBackground()
    {
        // Arrange
        var library = Compile("Positions", "public interface IOwnGeolocation : IGeolocation { BackgroundListening Background { get; } }", References());

        // Act
        var diagnostics = await AnalyzeAsync("", "Wear OS", references: [ToReference(library)]);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("IsShowingUser", "watchOS", "NSLocationWhenInUseUsageDescription")]
    [InlineData("IsFollowingUser", "Wear OS", "android.permission.ACCESS_COARSE_LOCATION")]
    public async Task MapThatShowsTheUser_NeedsTheLocation(string parameter, string platform, string location)
    {
        // Arrange
        var page = PageWithAMap(parameter);

        // Act
        var undeclared = await AnalyzeAsync(page, platform, references: MapReferences());
        var declared = await AnalyzeAsync(page, platform, location, references: MapReferences());

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"Map.{parameter} doesn't work on {platform} until the app's project has <WatchiousUsageDescription Include=\"Location\" Text=\"...\" />");
        declared.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("watchOS")]
    [InlineData("Wear OS")]
    public async Task MapWithoutTheUser_NeedsNothing(string platform)
    {
        // Act
        var diagnostics = await AnalyzeAsync(PageWithAMap("MapType"), platform, references: MapReferences());

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("watchOS", "NSBluetoothAlwaysUsageDescription")]
    [InlineData("Wear OS", "android.permission.BLUETOOTH_SCAN")]
    public async Task Bluetooth_NeedsItsOwnDeclarationAlone(string platform, string declaration)
    {
        // Arrange
        var bluetooth = MetadataReference.CreateFromFile(typeof(IBluetooth).Assembly.Location);
        const string Page = "public class StrapPage(global::Watchious.Bluetooth.IBluetooth bluetooth) { }";

        // Act
        var undeclared = await AnalyzeAsync(Page, platform, references: [bluetooth]);
        var declared = await AnalyzeAsync(Page, platform, declaration, references: [bluetooth]);
        var unused = await AnalyzeAsync("", platform, references: [bluetooth]);

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"IBluetooth doesn't work on {platform} until the app's project has <WatchiousUsageDescription Include=\"Bluetooth\" Text=\"...\" />");
        declared.ShouldBeEmpty();
        unused.ShouldBeEmpty();
    }

    [Theory]
    [InlineData(typeof(IPrivateCloudCompute), "PrivateCloudCompute", "com.apple.developer.private-cloud-compute")]
    [InlineData(typeof(IAppleSignInAuthenticator), "SignInWithApple", "com.apple.developer.applesignin")]
    public async Task ApplesOwnServices_NeedTheirEntitlementOnAnAppleWatch(Type service, string entitlement, string key)
    {
        // Arrange
        var package = MetadataReference.CreateFromFile(service.Assembly.Location);
        var page = $"public class AnyPage(global::{service.FullName} service) {{ }}";

        // Act
        var undeclared = await AnalyzeAsync(page, "watchOS", references: [package]);
        var declared = await AnalyzeAsync(page, "watchOS", key, references: [package]);
        var onWearOS = await AnalyzeAsync(page, "Wear OS", references: [package]);

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"{service.Name} doesn't work on watchOS until the app's project has <WatchiousEntitlement Include=\"{entitlement}\" />");
        declared.ShouldBeEmpty();
        onWearOS.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("AtHome", "NSWidgetWantsLocation", "<WatchiousGlanceCard Include=\"...\" UsesLocation=\"true\" />")]
    [InlineData("AtWork", "NSWidgetWantsLocation", "<WatchiousGlanceCard Include=\"...\" UsesLocation=\"true\" />")]
    [InlineData("AtSchool", "NSWidgetWantsLocation", "<WatchiousGlanceCard Include=\"...\" UsesLocation=\"true\" />")]
    [InlineData("DuringCommute", "NSWidgetWantsLocation", "<WatchiousGlanceCard Include=\"...\" UsesLocation=\"true\" />")]
    [InlineData("Near", "NSWidgetWantsLocation", "<WatchiousGlanceCard Include=\"...\" UsesLocation=\"true\" />")]
    [InlineData("AtWakeUp", "NSHealthShareUsageDescription", "<WatchiousUsageDescription Include=\"HealthRead\" Text=\"...\" />")]
    [InlineData("AtBedtime", "NSHealthShareUsageDescription", "<WatchiousUsageDescription Include=\"HealthRead\" Text=\"...\" />")]
    [InlineData("DuringWorkout", "NSHealthShareUsageDescription", "<WatchiousUsageDescription Include=\"HealthRead\" Text=\"...\" />")]
    public async Task RelevanceOfACard_NeedsWhatTheWatchReadsForIt(string relevance, string key, string item)
    {
        // Arrange
        var package = MetadataReference.CreateFromFile(typeof(Watchious.Glance.GlanceRelevance).Assembly.Location);
        var arguments = relevance == "Near" ? "(new Location(1, 2), 3)" : "";
        var card = $"public class AnyCard {{ public object When => global::Watchious.Glance.GlanceRelevance.{relevance}{arguments}; }}";

        // Act
        var undeclared = await AnalyzeAsync(card, "watchOS", references: [package]);
        var declared = await AnalyzeAsync(card, "watchOS", key, references: [package]);
        var onWearOS = await AnalyzeAsync(card, "Wear OS", references: [package]);

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"GlanceRelevance.{relevance} doesn't work on watchOS until the app's project has {item}");
        declared.ShouldBeEmpty();
        onWearOS.ShouldBeEmpty();
    }

    [Fact]
    public async Task RelevanceOfACard_AtATimeOrWithHeadphones_NeedsNothing()
    {
        // Arrange
        var package = MetadataReference.CreateFromFile(typeof(Watchious.Glance.GlanceRelevance).Assembly.Location);
        const string Card = """
            public class AnyCard
            {
                public object[] When => [global::Watchious.Glance.GlanceRelevance.WithHeadphones, global::Watchious.Glance.GlanceRelevance.Between(default, default)];
            }
            """;

        // Act
        var diagnostics = await AnalyzeAsync(Card, "watchOS", references: [package]);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("watchOS", "NSMicrophoneUsageDescription")]
    [InlineData("Wear OS", "android.permission.RECORD_AUDIO")]
    public async Task Recorder_NeedsTheMicrophone(string platform, string declaration)
    {
        // Arrange
        const string Page = "public class MemoPage(global::Watchious.Audio.IAudioManager audio) { public void Record() => audio.CreateRecorder(); }";

        // Act
        var undeclared = await AnalyzeAsync(Page, platform, references: [AudioReference()]);
        var declared = await AnalyzeAsync(Page, platform, declaration, references: [AudioReference()]);

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"IAudioManager.CreateRecorder doesn't work on {platform} until the app's project has <WatchiousUsageDescription Include=\"Microphone\" Text=\"...\" />");
        declared.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("watchOS")]
    [InlineData("Wear OS")]
    public async Task SoundsAlone_NeedNothing(string platform)
    {
        // Arrange
        const string Page = "public class BeepPage(global::Watchious.Audio.IAudioManager audio) { public void Beep(System.IO.Stream beep) => audio.CreatePlayer(beep).Play(); }";

        // Act
        var diagnostics = await AnalyzeAsync(Page, platform, references: [AudioReference()]);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task RecorderInALibrary_WarnsInTheApp()
    {
        // Arrange
        var recording = Compile("Memos", "public class Memo(global::Watchious.Audio.IAudioManager audio) { public void Record() => audio.CreateRecorder().StartAsync(); }", [.. References(), AudioReference()]);
        var playing = Compile("Beeps", "public class Beep(global::Watchious.Audio.IAudioPlayer beep) { public void Play() => beep.Play(); }", [.. References(), AudioReference()]);

        // Act
        var diagnostics = await AnalyzeAsync("", "Wear OS", references: [AudioReference(), ToReference(playing), ToReference(recording)]);

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldStartWith("IAudioManager.CreateRecorder, which Memos uses, doesn't work on Wear OS");
    }

    [Theory]
    [InlineData("watchOS")]
    [InlineData("Wear OS")]
    public async Task RecordingInTheBackground_NeedsItsProperty(string platform)
    {
        // Arrange
        const string Page = "public class MemoPage { public object Options => new global::Watchious.Audio.AudioRecorderOptions { Background = new global::Watchious.Audio.BackgroundRecording() }; }";

        // Act
        var undeclared = await AnalyzeAsync(Page, platform, references: [AudioReference()]);
        var declared = await AnalyzeAsync(Page, platform, "WatchiousBackgroundRecording", references: [AudioReference()]);

        // Assert
        undeclared.ShouldHaveSingleItem().GetMessage()
            .ShouldBe($"BackgroundRecording doesn't work on {platform} until the app's project has <WatchiousBackgroundRecording>true</WatchiousBackgroundRecording>");
        declared.ShouldBeEmpty();
    }

    [Fact]
    public async Task ServiceUsedInALibrary_WarnsInTheApp()
    {
        // Arrange
        var library = Compile("Pages", "public class StepsPage(IPedometer pedometer) { }", References());

        // Act
        var diagnostics = await AnalyzeAsync("", "Wear OS", references: [ToReference(library)]);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Location.IsInSource.ShouldBeFalse();
        diagnostic.GetMessage().ShouldStartWith("IPedometer, which Pages uses, doesn't work on Wear OS");
    }

    [Theory]
    [InlineData("LocationAlways", "NSLocationAlwaysAndWhenInUseUsageDescription", "android.permission.ACCESS_BACKGROUND_LOCATION")]
    [InlineData("Microphone", "NSMicrophoneUsageDescription", "android.permission.RECORD_AUDIO")]
    [InlineData("Bluetooth", "NSBluetoothAlwaysUsageDescription", "android.permission.BLUETOOTH_CONNECT")]
    public async Task PermissionWithoutItsDeclaration_Warns(string permission, string infoPlistKey, string androidPermission)
    {
        // Arrange
        var page = $"public class Page(IPermissions permissions) {{ public void Ask() => permissions.RequestAsync<Permissions.{permission}>(); }}";

        // Act
        var onWatchOS = await AnalyzeAsync(page, "watchOS");
        var onWearOS = await AnalyzeAsync(page, "Wear OS");
        var declaredOnWatchOS = await AnalyzeAsync(page, "watchOS", infoPlistKey);
        var declaredOnWearOS = await AnalyzeAsync(page, "Wear OS", androidPermission);

        // Assert
        var item = $"<WatchiousUsageDescription Include=\"{permission}\" Text=\"...\" />";
        onWatchOS.ShouldHaveSingleItem().GetMessage().ShouldBe($"Permissions.{permission} doesn't work on watchOS until the app's project has {item}");
        onWearOS.ShouldHaveSingleItem().GetMessage().ShouldBe($"Permissions.{permission} doesn't work on Wear OS until the app's project has {item}");
        declaredOnWatchOS.ShouldBeEmpty();
        declaredOnWearOS.ShouldBeEmpty();
    }

    [Fact]
    public async Task PermissionWithoutAnyDeclaration_IsFine()
    {
        // Act
        var diagnostics = await AnalyzeAsync("public class Page(IPermissions permissions) { public void Ask() => permissions.RequestAsync<Permissions.PostNotifications>(); }", "Wear OS");

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task PermissionAskedForInALibrary_WarnsInTheApp()
    {
        // Arrange
        var library = Compile("Pages", "public class MemoPage(IPermissions permissions) { public void Ask() => permissions.RequestAsync<Permissions.Microphone>(); }", References());

        // Act
        var diagnostics = await AnalyzeAsync("", "watchOS", references: [ToReference(library)]);

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldStartWith("Permissions.Microphone, which Pages uses, doesn't work on watchOS");
    }

    [Fact]
    public async Task LibraryThatAnswersThePermissions_IsFine()
    {
        // Arrange
        var library = Compile(
            "Fakes",
            """
            public class FakePermissions : IPermissions
            {
                public System.Threading.Tasks.Task<PermissionStatus> CheckStatusAsync<T>() where T : Permissions.BasePermission, new() => System.Threading.Tasks.Task.FromResult(typeof(T) == typeof(Permissions.Microphone) ? PermissionStatus.Denied : PermissionStatus.Granted);
                public System.Threading.Tasks.Task<PermissionStatus> RequestAsync<T>() where T : Permissions.BasePermission, new() => CheckStatusAsync<T>();
                public bool ShouldShowRationale<T>() where T : Permissions.BasePermission, new() => false;
            }
            """,
            References());

        // Act
        var diagnostics = await AnalyzeAsync("", "watchOS", references: [ToReference(library)]);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task LibraryThatProvidesTheService_IsFine()
    {
        // Arrange
        var library = Compile("Sensors", "public interface ICountingPedometer : IPedometer { }", References());

        // Act
        var diagnostics = await AnalyzeAsync("", "Wear OS", references: [ToReference(library)]);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task TypeOfTheSameNameElsewhere_IsFine()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            "public class MapPage(Maps.IGeolocation geolocation) { }",
            "watchOS",
            otherTypes: "namespace Maps { public interface IGeolocation { } }");

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task ProjectThatIsNoWatchApp_IsFine()
    {
        // Act
        var diagnostics = await AnalyzeAsync(LocationPage, platform: "");

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    // What the Razor compiler makes of <Map IsShowingUser="true" />.
    private static string PageWithAMap(string parameter) =>
        $$"""
        public class MapPage : ComponentBase
        {
            protected override void BuildRenderTree(Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder builder)
            {
                builder.OpenComponent<global::Watchious.Controls.Maps.Map>(0);
                builder.AddComponentParameter(1, nameof(global::Watchious.Controls.Maps.Map.{{parameter}}), null);
                builder.CloseComponent();
            }
        }
        """;

    private static MetadataReference AudioReference() => MetadataReference.CreateFromFile(typeof(IAudioManager).Assembly.Location);

    private static MetadataReference[] MapReferences() =>
        [MetadataReference.CreateFromFile(typeof(Map).Assembly.Location), MetadataReference.CreateFromFile(typeof(View).Assembly.Location)];

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(
        string types,
        string platform,
        string declarations = "",
        string assemblyAttributes = "",
        string otherTypes = "",
        MetadataReference[]? references = null)
    {
        var compilation = Compile("App", types, [.. References(), .. references ?? []], assemblyAttributes, otherTypes);
        var properties = new BuildProperties(new()
        {
            ["WatchiousDeclarationPlatform"] = platform,
            ["WatchiousDeclarations"] = declarations,
        });
        var options = new AnalyzerOptions([], properties);
        return compilation
            .WithAnalyzers([new DeclarationAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    private static CSharpCompilation Compile(string name, string types, IEnumerable<MetadataReference> references, string assemblyAttributes = "", string otherTypes = "")
    {
        var source = $"""
            using Microsoft.AspNetCore.Components;
            using Watchious.Essentials;
            using Watchious.Push;
            {assemblyAttributes}
            namespace App
            {"{"}
            {types}
            {"}"}
            {otherTypes}
            """;
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return compilation;
    }

    private static MetadataReference ToReference(CSharpCompilation library)
    {
        using var stream = new MemoryStream();
        library.Emit(stream).Success.ShouldBeTrue();
        return MetadataReference.CreateFromImage(stream.ToArray());
    }

    private static IEnumerable<MetadataReference> References()
    {
        var watchious = new[] { typeof(IGeolocation).Assembly.Location, typeof(IPushNotifications).Assembly.Location };
        var framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal) || Path.GetFileName(path) == "Microsoft.AspNetCore.Components.dll");
        return watchious.Concat(framework).Select(path => MetadataReference.CreateFromFile(path));
    }
}
