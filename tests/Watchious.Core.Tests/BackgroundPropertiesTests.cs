using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// WatchiousBackgroundLocation and WatchiousBackgroundRecording, with which a project allows what goes on with the wrist down.
public sealed class BackgroundPropertiesTests : IDisposable
{
    private const string Location = "WatchiousBackgroundLocation";
    private const string Recording = "WatchiousBackgroundRecording";
    private const string Services = "com.kebechet.watchious.";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-background").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData(Location, "WatchiousLocationService", "location", "FOREGROUND_SERVICE_LOCATION")]
    [InlineData(Recording, "WatchiousRecordingService", "microphone", "FOREGROUND_SERVICE_MICROPHONE")]
    public async Task Manifest_OfAnAppWithTheProperty_HasTheServiceAndItsPermissions(string property, string service, string type, string permission)
    {
        // Act
        var manifest = await WriteManifestAsync(Allow(property));

        // Assert
        ReadServices(manifest).ShouldBe([(Services + service, type)]);
        ReadPermissions(manifest).ShouldBe(["FOREGROUND_SERVICE", permission, "POST_NOTIFICATIONS"]);
    }

    [Fact]
    public async Task Manifest_OfAnAppWithEverything_HasAllServicesAndEachPermissionOnce()
    {
        // Act
        var manifest = await WriteManifestAsync($"""
            <PropertyGroup>
              <WatchiousRuntimeSession>Mindfulness</WatchiousRuntimeSession>
            </PropertyGroup>
            {Allow(Location)}
            {Allow(Recording)}
            <ItemGroup>
              <WatchiousManifestPermission Include="FOREGROUND_SERVICE_LOCATION" />
              <WatchiousUsageDescription Include="Location" Text="Shows your way." />
              <WatchiousUsageDescription Include="Microphone" Text="Records your memos." />
            </ItemGroup>
            """);

        // Assert
        ReadServices(manifest).ShouldBe(
            [
                (Services + "WatchiousSessionService", "health"),
                (Services + "WatchiousLocationService", "location"),
                (Services + "WatchiousRecordingService", "microphone"),
            ]);
        ReadPermissions(manifest).ShouldBe(
            [
                "ACCESS_COARSE_LOCATION", "ACCESS_FINE_LOCATION", "FOREGROUND_SERVICE", "FOREGROUND_SERVICE_HEALTH",
                "FOREGROUND_SERVICE_LOCATION", "FOREGROUND_SERVICE_MICROPHONE", "HIGH_SAMPLING_RATE_SENSORS", "POST_NOTIFICATIONS",
                "RECORD_AUDIO", "WAKE_LOCK",
            ]);
    }

    [Fact]
    public async Task Manifest_OfAnAppWithoutTheProperties_HasNoServiceForThem()
    {
        // Act
        var manifest = await WriteManifestAsync("""<ItemGroup><WatchiousUsageDescription Include="Location" Text="Shows your way." /></ItemGroup>""");

        // Assert
        ReadServices(manifest).ShouldBeEmpty();
        ReadPermissions(manifest).ShouldBe(["ACCESS_COARSE_LOCATION", "ACCESS_FINE_LOCATION"]);
    }

    [Theory]
    [InlineData(Location, "true", $"[location] [Location for {Location}]")]
    [InlineData(Location, "false", "[] []")]
    [InlineData(Location, "", "[] []")]
    [InlineData(Recording, "true", $"[audio] [Microphone for {Recording}]")]
    [InlineData(Recording, "", "[] []")]
    public async Task AppleWatch_GetsTheBackgroundMode_AndNeedsTheUsageDescription(string property, string value, string expected)
    {
        // Arrange
        var project = WriteProject($"<PropertyGroup><{property}>{value}</{property}></PropertyGroup>");

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadAppleWatch");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain($"read: {expected}");
    }

    [Theory]
    [InlineData(Location)]
    [InlineData(Recording)]
    public async Task PreviewAndAnalyzer_LearnOfTheProperty(string property)
    {
        // Arrange
        const string Preview = "<PropertyGroup><WatchiousIsPreview>true</WatchiousIsPreview></PropertyGroup>";

        // Act
        var with = await MSBuildRun.StartAsync(WriteProject(Preview + Allow(property)), "ReadPreview");
        var without = await MSBuildRun.StartAsync(WriteProject(Preview), "ReadPreview");

        // Assert
        with.Output.ShouldContain($"read: [{property}=true] [{property}]");
        without.Output.ShouldContain("read: [] []");
    }

    private static string Allow(string property)
    {
        return $"<PropertyGroup><{property}>true</{property}></PropertyGroup>";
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
              <Import Project="{build}BackgroundRecording.targets" />
              <Target Name="_WatchiousWriteLanguageResources" />
              <Target Name="ReadAppleWatch">
                <Message Importance="high" Text="read: [@(WatchiousBackgroundMode)] [@(WatchiousRequiredUsageDescription->'%(Identity) for %(RequiredBy)')]" />
              </Target>
              <Target Name="ReadPreview">
                <Message Importance="high" Text="read: [@(AssemblyMetadata->'%(Identity)=%(Value)')] [@(_WatchiousDeclaration)]" />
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
