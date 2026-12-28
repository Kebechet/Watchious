using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// The permissions that <WatchiousUsageDescription Include="Bluetooth" /> gives a Wear OS app.
public sealed class BluetoothManifestTests : IDisposable
{
    private const string Bluetooth = """<ItemGroup><WatchiousUsageDescription Include="Bluetooth" Text="Reads your strap." /></ItemGroup>""";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-bluetooth").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task AnAppWithBluetooth_FindsNoLocation_ExceptOnWearOS3WhichNeedsIt()
    {
        // Act
        var (permissions, declarations) = await ReadPermissionsAsync(Bluetooth);

        // Assert
        permissions.ShouldBe(
            [
                "ACCESS_FINE_LOCATION maxSdkVersion=30", "BLUETOOTH maxSdkVersion=30", "BLUETOOTH_ADMIN maxSdkVersion=30", "BLUETOOTH_CONNECT",
                "BLUETOOTH_SCAN usesPermissionFlags=neverForLocation",
            ]);
        declarations.ShouldNotContain("LOCATION");
    }

    [Fact]
    public async Task AnAppWithTheLocationToo_HasItOnEveryWatch()
    {
        // Act
        var (permissions, _) = await ReadPermissionsAsync(Bluetooth
            + """<ItemGroup><WatchiousUsageDescription Include="Location" Text="Shows your way." /></ItemGroup>""");

        // Assert
        permissions.Where(permission => permission.StartsWith("ACCESS", StringComparison.Ordinal)).ShouldBe(["ACCESS_COARSE_LOCATION", "ACCESS_FINE_LOCATION"]);
        permissions.ShouldContain("BLUETOOTH_SCAN usesPermissionFlags=neverForLocation");
    }

    [Fact]
    public async Task AnAppThatWantsBeacons_KeepsWhatItsOwnManifestSays()
    {
        // Arrange
        await File.WriteAllTextAsync(Path.Combine(_folder, "AndroidManifest.xml"), """
            <manifest xmlns:android="http://schemas.android.com/apk/res/android">
              <uses-permission android:name="android.permission.BLUETOOTH_SCAN" />
              <uses-permission android:name="android.permission.ACCESS_FINE_LOCATION" />
            </manifest>
            """, TestContext.Current.CancellationToken);

        // Act
        var (permissions, _) = await ReadPermissionsAsync("<PropertyGroup><AndroidManifest>AndroidManifest.xml</AndroidManifest></PropertyGroup>" + Bluetooth);

        // Assert
        permissions.ShouldBe(["BLUETOOTH maxSdkVersion=30", "BLUETOOTH_ADMIN maxSdkVersion=30", "BLUETOOTH_CONNECT", "BLUETOOTH_SCAN"]);
    }

    private async Task<(List<string> Permissions, string Declarations)> ReadPermissionsAsync(string content)
    {
        var build = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "build", "Watchious.Sdk.");
        var project = Path.Combine(_folder, "App.proj");
        await File.WriteAllTextAsync(project, $"""
            <Project>
              <PropertyGroup>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <WatchiousTargetPlatform>android</WatchiousTargetPlatform>
                <AndroidApplication>true</AndroidApplication>
              </PropertyGroup>
              {content}
              <Import Project="{build}Declarations.targets" />
              <Target Name="_WatchiousWriteLanguageResources" />
              <Target Name="Read" DependsOnTargets="_WatchiousWriteManifestOverlay">
                <Message Importance="high" Text="declared: @(_WatchiousDeclaration)" />
              </Target>
            </Project>
            """, TestContext.Current.CancellationToken);
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "Read");
        exitCode.ShouldBe(0, output);
        var manifest = XElement.Load(Path.Combine(_folder, "obj", "Watchious.Declarations.AndroidManifest.xml"));
        var permissions = manifest.Elements("uses-permission")
            .Select(permission => string.Join(' ', permission.Attributes().Select(attribute => attribute.Name.LocalName == "name"
                ? attribute.Value.Replace("android.permission.", "")
                : $"{attribute.Name.LocalName}={attribute.Value}")))
            .Order(StringComparer.Ordinal).ToList();
        return (permissions, output[output.IndexOf("declared: ", StringComparison.Ordinal)..]);
    }
}
