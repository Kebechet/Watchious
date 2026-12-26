using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// Watchious.Sdk.Companion.targets, with stand-ins for .NET for iOS's targets and for the watch project. The whole build needs a Mac:
// package-smoke.sh and companion-ipa.sh.
public sealed class CompanionTests
{
    private const string OwnVersion = "<ApplicationDisplayVersion>1.0</ApplicationDisplayVersion><ApplicationVersion>1</ApplicationVersion>";

    [Fact]
    public async Task WatchApp_IsBuiltWithTheVersionOfTheIPhoneApp()
    {
        // Act
        var output = await BuildAsync("version", OwnVersion);

        // Assert
        output.ShouldContain("version=2.5 (42)");
        output.ShouldContain("companion of com.example.app");
        output.ShouldContain("net10.0-watchos ios-arm64 Release");
    }

    [Fact]
    public async Task ReleaseOfTheIPhoneApp_DoesNotPackTheWatchAppOnItsOwn()
    {
        // Act
        var output = await BuildAsync("release", OwnVersion, "-p:BuildIpa=true", "-p:ArchiveOnBuild=true");

        // Assert
        output.ShouldContain("package=false archive=false");
    }

    private static async Task<string> BuildAsync(string name, string watchProperties, params string[] arguments)
    {
        var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "Companion", name)).FullName;
        var targets = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "build", "Watchious.Sdk.Companion.targets");
        await File.WriteAllTextAsync(Path.Combine(folder, "Watch.proj"), $"""
            <Project>
              <PropertyGroup>{watchProperties}</PropertyGroup>
              <Target Name="Show">
                <Message Importance="high" Text="version=$(ApplicationDisplayVersion) ($(ApplicationVersion))" />
                <Message Importance="high" Text="companion of $(WatchiousCompanionAppBundleIdentifier)" />
                <Message Importance="high" Text="$(TargetFramework) $(RuntimeIdentifier) $(Configuration)" />
                <Message Importance="high" Text="package=$(BuildIpa) archive=$(ArchiveOnBuild)" />
              </Target>
            </Project>
            """, TestContext.Current.CancellationToken);

        var phone = Path.Combine(folder, "Phone.proj");
        await File.WriteAllTextAsync(phone, $"""
            <Project>
              <PropertyGroup>
                <TargetFrameworkVersion>v10.0</TargetFrameworkVersion>
                <RuntimeIdentifier>ios-arm64</RuntimeIdentifier>
                <Configuration>Release</Configuration>
              </PropertyGroup>
              <ItemGroup><WatchiousWatchApp Include="Watch.proj" /></ItemGroup>
              <Target Name="_ReadAppManifest">
                <PropertyGroup>
                  <_BundleIdentifier>com.example.app</_BundleIdentifier>
                  <_CFBundleShortVersionString>2.5</_CFBundleShortVersionString>
                  <_CFBundleVersion>42</_CFBundleVersion>
                </PropertyGroup>
              </Target>
              <Target Name="_DetectSigningIdentity" />
              <Import Project="{targets}" />
              <Target Name="ShowWatchBuild" DependsOnTargets="_WatchiousDescribeWatchBuild">
                <MSBuild Projects="@(_WatchiousWatchProject)" Targets="Show" />
              </Target>
            </Project>
            """, TestContext.Current.CancellationToken);

        var (exitCode, output) = await MSBuildRun.StartAsync(phone, "ShowWatchBuild", arguments);
        exitCode.ShouldBe(0, output);
        return output;
    }
}
