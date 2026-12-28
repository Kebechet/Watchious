using System.Reflection;
using System.Reflection.Emit;
using System.Xml.Linq;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Shouldly;
using Watchious.Essentials;
using Watchious.Preview;
using Xunit;

namespace Watchious.Core.Tests;

// GeolocationListeningRequest.Background, and WatchiousBackgroundLocation, with which a project allows it.
public sealed class BackgroundLocationTests : IDisposable
{
    private const string SessionService = "com.kebechet.watchious.WatchiousSessionService";
    private const string LocationService = "com.kebechet.watchious.WatchiousLocationService";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-location").FullName;
    private readonly ManualClock _clock = new();
    private ServiceProvider? _services;

    public void Dispose()
    {
        _services?.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Listening_InAnAppThatDoesntAllowTheBackground_ThrowsAndNamesTheProperty()
    {
        // Arrange
        var geolocation = CreatePreview(isDeclared: false);

        // Act
        var start = () => geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { Background = new BackgroundListening() });

        // Assert
        var exception = await start.ShouldThrowAsync<FeatureNotSupportedException>();
        exception.Message.ShouldContain("<WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>");
        geolocation.IsListeningForeground.ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Listening_GivesPositions(bool isInBackground)
    {
        // Arrange
        var geolocation = CreatePreview(isDeclared: isInBackground);
        var positions = 0;
        geolocation.LocationChanged += (_, _) => positions++;

        // Act
        var isStarted = await geolocation.StartListeningForegroundAsync(new GeolocationListeningRequest { Background = isInBackground ? new BackgroundListening() : null });
        _clock.Advance(TimeSpan.FromSeconds(1));
        geolocation.StopListeningForeground();
        _clock.Advance(TimeSpan.FromSeconds(1));

        // Assert
        isStarted.ShouldBeTrue();
        positions.ShouldBe(1);
    }

    [Fact]
    public async Task Manifest_OfAnAppWithTheProperty_HasTheServiceAndItsPermissions()
    {
        // Act
        var manifest = await WriteManifestAsync("<PropertyGroup><WatchiousBackgroundLocation>true</WatchiousBackgroundLocation></PropertyGroup>");

        // Assert
        ReadServices(manifest).ShouldBe([(LocationService, "location")]);
        ReadPermissions(manifest).ShouldBe(["FOREGROUND_SERVICE", "FOREGROUND_SERVICE_LOCATION", "POST_NOTIFICATIONS"]);
    }

    [Fact]
    public async Task Manifest_OfAnAppWithASessionToo_HasBothServicesAndEachPermissionOnce()
    {
        // Act
        var manifest = await WriteManifestAsync("""
            <PropertyGroup>
              <WatchiousRuntimeSession>Mindfulness</WatchiousRuntimeSession>
              <WatchiousBackgroundLocation>true</WatchiousBackgroundLocation>
            </PropertyGroup>
            <ItemGroup>
              <WatchiousManifestPermission Include="FOREGROUND_SERVICE_LOCATION" />
              <WatchiousUsageDescription Include="Location" Text="Shows your way." />
            </ItemGroup>
            """);

        // Assert
        ReadServices(manifest).ShouldBe([(SessionService, "health"), (LocationService, "location")]);
        ReadPermissions(manifest).ShouldBe(
            [
                "ACCESS_COARSE_LOCATION", "ACCESS_FINE_LOCATION", "FOREGROUND_SERVICE", "FOREGROUND_SERVICE_HEALTH",
                "FOREGROUND_SERVICE_LOCATION", "HIGH_SAMPLING_RATE_SENSORS", "POST_NOTIFICATIONS", "WAKE_LOCK",
            ]);
    }

    [Fact]
    public async Task Manifest_OfAnAppWithoutTheProperty_HasNoServiceForIt()
    {
        // Act
        var manifest = await WriteManifestAsync("""<ItemGroup><WatchiousUsageDescription Include="Location" Text="Shows your way." /></ItemGroup>""");

        // Assert
        ReadServices(manifest).ShouldBeEmpty();
        ReadPermissions(manifest).ShouldBe(["ACCESS_COARSE_LOCATION", "ACCESS_FINE_LOCATION"]);
    }

    [Theory]
    [InlineData("true", "[location] [Location for WatchiousBackgroundLocation]")]
    [InlineData("false", "[] []")]
    [InlineData("", "[] []")]
    public async Task AppleWatch_GetsTheBackgroundMode_AndNeedsTheUsageDescription(string value, string expected)
    {
        // Arrange
        var project = WriteProject($"<PropertyGroup><WatchiousBackgroundLocation>{value}</WatchiousBackgroundLocation></PropertyGroup>");

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadAppleWatch");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain($"read: {expected}");
    }

    [Theory]
    [InlineData("true", "[true] [WatchiousBackgroundLocation]")]
    [InlineData("", "[] []")]
    public async Task PreviewAndAnalyzer_LearnOfTheProperty(string value, string expected)
    {
        // Arrange
        var project = WriteProject($"""
            <PropertyGroup>
              <WatchiousIsPreview>true</WatchiousIsPreview>
              <WatchiousBackgroundLocation>{value}</WatchiousBackgroundLocation>
            </PropertyGroup>
            """);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadPreview");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain($"read: {expected}");
    }

    private IGeolocation CreatePreview(bool isDeclared)
    {
        var assembly = AssemblyBuilder.DefineDynamicAssembly(new AssemblyName("App"), AssemblyBuilderAccess.Run);
        if (isDeclared)
        {
            var attribute = typeof(AssemblyMetadataAttribute).GetConstructor([typeof(string), typeof(string)])!;
            assembly.SetCustomAttribute(new CustomAttributeBuilder(attribute, ["WatchiousBackgroundLocation", "true"]));
        }

        var services = new ServiceCollection();
        services.AddSingleton(TestWatchEvents.Unguarded);
        services.AddSingleton<TimeProvider>(_clock);
        PreviewEssentials.AddTo(services, new PreviewWatch(PreviewPlatform.WearOS) { AppAssembly = assembly });
        services.AddLogging(logging => logging.ClearProviders());
        _services = services.BuildServiceProvider();
        return _services.GetRequiredService<IGeolocation>();
    }

    private async Task<XElement> WriteManifestAsync(string content)
    {
        var project = WriteProject(content);
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "_WatchiousWriteManifestOverlay");
        exitCode.ShouldBe(0, output);
        return XElement.Load(Path.Combine(_folder, "obj", "Watchious.Declarations.AndroidManifest.xml"));
    }

    private string WriteProject(string content)
    {
        var build = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "build", "Watchious.Sdk.");
        var project = Path.Combine(_folder, "App.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <WatchiousTargetPlatform>android</WatchiousTargetPlatform>
                <AndroidApplication>true</AndroidApplication>
              </PropertyGroup>
              {content}
              <Import Project="{build}Declarations.targets" />
              <Import Project="{build}RuntimeSession.targets" />
              <Import Project="{build}BackgroundLocation.targets" />
              <Target Name="_WatchiousWriteLanguageResources" />
              <Target Name="ReadAppleWatch">
                <Message Importance="high" Text="read: [@(WatchiousBackgroundMode)] [@(WatchiousRequiredUsageDescription->'%(Identity) for %(RequiredBy)')]" />
              </Target>
              <Target Name="ReadPreview">
                <Message Importance="high" Text="read: [@(AssemblyMetadata->WithMetadataValue('Identity', 'WatchiousBackgroundLocation')->'%(Value)')] [@(_WatchiousDeclaration)]" />
              </Target>
            </Project>
            """);
        return project;
    }

    private static List<(string Name, string Type)> ReadServices(XElement manifest)
    {
        return manifest.Descendants("service").Select(service => (Android(service, "name"), Android(service, "foregroundServiceType"))).ToList();
    }

    private static List<string> ReadPermissions(XElement manifest)
    {
        return manifest.Elements("uses-permission").Select(permission => Android(permission, "name").Replace("android.permission.", "")).Order(StringComparer.Ordinal).ToList();
    }

    private static string Android(XElement element, string name)
    {
        return element.Attribute(XNamespace.Get("http://schemas.android.com/apk/res/android") + name)!.Value;
    }
}
