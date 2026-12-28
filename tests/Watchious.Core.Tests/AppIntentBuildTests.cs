using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// src/Watchious.AppIntents/build, with a project's WatchiousAppIntent items.
public sealed class AppIntentBuildTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-intent-build").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Items_BecomeSwiftAndTexts_AndTheAppLearnsOfThem()
    {
        // Arrange
        var project = WriteProject("""
            <WatchiousAppIntent Include="start_run" Title="Start; run" Description="50 % faster &amp; &quot;better&quot;" Phrases="Start a run with {app};Run in {app}" Icon="Run" OpensApp="True" ActionButton="StartWorkout" />
            <WatchiousAppIntent Include="start_run" Language="sk" Title="Začať beh" Phrases="Začni beh v aplikácii {app}" />
            <WatchiousAppIntent Include="quiet" Title="Quiet" />
            """);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadAppleWatch");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("read: [Watchious.AppIntents=start_run:true:StartWorkout,quiet:false:]", Case.Sensitive);
        output.ShouldContain("languages: [sk]");
        output.ShouldContain("host: [AppIntents.swift;AppIntents.g.swift]");
        output.Split('\n').Select(line => line.Trim()).Single(line => line.StartsWith("resources: ", StringComparison.Ordinal))["resources: ".Length..].Replace('\\', '/').Split(' ')
            .ShouldBe(
                ["en.lproj/AppShortcuts.strings", "en.lproj/WatchiousAppIntents.strings", "sk.lproj/AppShortcuts.strings", "sk.lproj/WatchiousAppIntents.strings"],
                ignoreOrder: true);
        var swift = await File.ReadAllTextAsync(Path.Combine(_folder, "obj", "watchious-app-intents", "files", "AppIntents.g.swift"), TestContext.Current.CancellationToken);
        swift.ShouldContain("defaultValue: \"Start; run\"");
        swift.ShouldContain("defaultValue: \"50 % faster & \\\"better\\\"\"");
        swift.ShouldContain("struct WatchiousStartWorkout: StartWorkoutIntent {");
        swift.ShouldContain("""phrases: ["Start a run with \(.applicationName)", "Run in \(.applicationName)"]""");
    }

    [Fact]
    public async Task Mistake_StopsEachBuild_WithItsCode()
    {
        // Arrange
        var project = WriteProject("""<WatchiousAppIntent Include="start_run" />""");

        // Act
        var first = await MSBuildRun.StartAsync(project, "_WatchiousWriteAppIntents");
        var second = await MSBuildRun.StartAsync(project, "_WatchiousWriteAppIntents");

        // Assert
        foreach (var (exitCode, output) in new[] { first, second })
        {
            exitCode.ShouldBe(1, output);
            output.ShouldContain("error WATCHIOUS045: Watchious: The WatchiousAppIntent start_run needs a Title");
        }
    }

    [Fact]
    public async Task ProjectWithoutItems_WritesNothing()
    {
        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(WriteProject(""), "ReadAppleWatch;_WatchiousWriteAppIntents");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("read: []");
        output.ShouldContain("host: [AppIntents.swift]");
        Directory.Exists(Path.Combine(_folder, "obj")).ShouldBeFalse();
    }

    private string WriteProject(string items)
    {
        var root = HostCoverageTests.FindRepositoryRoot();
        var project = Path.Combine(_folder, "App.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <WatchiousDoctorTool>{Path.Combine(AppContext.BaseDirectory, "Watchious.Doctor.dll")}</WatchiousDoctorTool>
                <WatchiousWatchOSHostDirectory>{Path.Combine(root, "platforms", "watchOS", "Host")}/</WatchiousWatchOSHostDirectory>
                <_WatchiousDeclarationPlatform>watchOS</_WatchiousDeclarationPlatform>
              </PropertyGroup>
              <ItemGroup>
                <WatchiousWatchOSHostSource Include="AppIntents.swift" />
                {items}
              </ItemGroup>
              <Import Project="{Path.Combine(root, "src", "Watchious.AppIntents", "build", "Kebechet.Watchious.AppIntents.targets")}" />
              <Target Name="_WatchiousBuildDoctorTool" />
              <Target Name="_WatchiousFindLanguages" />
              <Target Name="_CollectBundleResources" />
              <Target Name="ReadAppleWatch" DependsOnTargets="_WatchiousTellAppItsIntents;_WatchiousFindLanguages;_CollectBundleResources">
                <Message Importance="high" Text="read: [@(RuntimeHostConfigurationOption->'%(Identity)=%(Value)')]" />
                <Message Importance="high" Text="languages: [@(_WatchiousFoundLanguage)]" />
                <Message Importance="high" Text="host: [@(WatchiousWatchOSHostSource->'%(Filename)%(Extension)')]" />
                <Message Importance="high" Text="resources: @(BundleResource->'%(LogicalName)', ' ')" />
              </Target>
            </Project>
            """);
        return project;
    }
}
