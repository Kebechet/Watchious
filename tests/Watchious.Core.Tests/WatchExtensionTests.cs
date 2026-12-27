using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// WatchiousWatchOSExtension (Watchious.Sdk.watchOS.Extensions.targets). Only a Mac builds the extension itself, in
// package-smoke.sh and watch-ipa.sh.
public sealed class WatchExtensionTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-extensions-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Folder_GetsItsNameAndTheAppsTitle()
    {
        // Arrange
        Write("Platforms/watchOS/Widgets/Steps.swift");
        Write("Platforms/watchOS/Widgets/Entitlements.plist");

        // Act
        var (exitCode, output) = await FindAsync("""<WatchiousWatchOSExtension Include="Platforms/watchOS/Widgets/" />""", "-p:WatchiousExtensionProvision=Mine");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain($"[Widgets|com.example.app.watchkitapp.Widgets|My app|Mine|{Full("Platforms/watchOS/Widgets/Entitlements.plist")}|{Full("Platforms/watchOS/Widgets")}]");
    }

    [Fact]
    public async Task Metadata_WinsOverTheDefaults()
    {
        // Arrange
        Write("Xcode/Steps Widget.appex/Info.plist");
        Write("Widgets.entitlements");

        // Act
        var (exitCode, output) = await FindAsync("""
            <WatchiousWatchOSExtension Include="Xcode/Steps Widget.appex" BundleIdentifier="com.example.app.watchkitapp.steps" DisplayName="Steps"
                                       CodesignProvision="Steps, development" Entitlements="Widgets.entitlements" />
            """, "-p:WatchiousExtensionProvision=Mine");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain($"[Steps Widget|com.example.app.watchkitapp.steps|Steps|Steps, development|{Full("Widgets.entitlements")}|");
    }

    [Fact]
    public async Task FolderWithoutSwift_FailsTheBuild()
    {
        // Arrange
        Write("Widgets/Steps.swift");
        Write("Other/Steps.cs");

        // Act
        var (exitCode, output) = await FindAsync("""<WatchiousWatchOSExtension Include="Widgets;Other;Missing;Missing.appex" />""");

        // Assert
        exitCode.ShouldNotBe(0);
        output.ShouldContain($"error WATCHIOUS040: Watchious: a WatchiousWatchOSExtension is a folder with Swift files, or an .appex that Xcode has built. This one is neither: {Full("Other")}, {Full("Missing")}, {Full("Missing.appex")}.");
    }

    [Theory]
    [InlineData("com.example.app.Widgets")]
    [InlineData("com.example.app.watchkitapp")]
    [InlineData("com.example.app.watchkitapp.My Widgets")]
    public async Task IdentifierOutsideTheApps_FailsTheBuild(string identifier)
    {
        // Arrange
        Write("Widgets/Steps.swift");

        // Act
        var (exitCode, output) = await FindAsync($"""<WatchiousWatchOSExtension Include="Widgets" BundleIdentifier="{identifier}" />""");

        // Assert
        exitCode.ShouldNotBe(0);
        output.ShouldContain($"error WATCHIOUS040: Watchious: the bundle identifier of a WatchiousWatchOSExtension must be the watch app's, com.example.app.watchkitapp, with a dot and letters, digits or hyphens after it, not {identifier}. Rename the folder, or set the item's BundleIdentifier.");
    }

    [Fact]
    public async Task TwoOfOneName_FailTheBuild()
    {
        // Arrange
        Write("One/Widgets/Steps.swift");
        Write("Two/Widgets/Steps.swift");

        // Act
        var (exitCode, output) = await FindAsync("""<WatchiousWatchOSExtension Include="One/Widgets;Two/Widgets" />""");

        // Assert
        exitCode.ShouldNotBe(0);
        output.ShouldContain("error WATCHIOUS040: Watchious: two WatchiousWatchOSExtension items have the same name: Widgets, Widgets.");
    }

    private Task<(int ExitCode, string Output)> FindAsync(string items, params string[] arguments)
    {
        var targets = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "build", "Watchious.Sdk.watchOS.Extensions.targets");
        var project = Path.Combine(_folder, "App.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <WatchiousBundleIdentifier>com.example.app.watchkitapp</WatchiousBundleIdentifier>
                <ApplicationTitle>My app</ApplicationTitle>
              </PropertyGroup>
              <ItemGroup>{items}</ItemGroup>
              <Import Project="{targets}" />
              <Target Name="Find" DependsOnTargets="_WatchiousFindExtensions">
                <Message Importance="high" Text="[%(_WatchiousExtension.Name)|%(BundleIdentifier)|%(DisplayName)|%(Provision)|%(Entitlements)|%(Identity)]" />
              </Target>
            </Project>
            """);
        return MSBuildRun.StartAsync(project, "Find", arguments);
    }

    private void Write(string file)
    {
        var path = Full(file);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
    }

    private string Full(string file)
    {
        return Path.GetFullPath(Path.Combine(_folder, file));
    }
}
