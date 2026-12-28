using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// src/Watchious.Glance/build, with a project's WatchiousControlWidget items.
public sealed class ControlBuildTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-control-build").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Items_BecomeSwiftForTheAppAndTheExtension_AndTheAppLearnsOfItsToggles()
    {
        // Arrange
        var project = WriteProject("""
            <WatchiousAppIntent Include="add_tap" Title="Add; a tap" Description="50 % more" Phrases="Tap in {app};Tap {app}" Icon="Plus" OpensApp="true" />
            <WatchiousAppIntent Include="add_tap" Language="de" Title="Tippen" />
            <WatchiousControlWidget Include="week" Title="Week; now" Description="50 % &quot;better&quot;" Icon="Calendar" Route="/week?a=1;b=2" />
            <WatchiousControlWidget Include="week" Language="sk" Title="Týždeň" />
            <WatchiousControlWidget Include="tap" AppIntent="add_tap" />
            <WatchiousControlWidget Include="silent" Title="Silent" Icon="Bell" OffIcon="Moon" IsToggle="True" />
            <WatchiousControlWidget Include="light" Title="Light" AppleSymbol="sun.max" OffAppleSymbol="moon" IsToggle="true" />
            """);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadAppleWatch");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("[Watchious.ControlToggles=silent,light]");
        output.ShouldNotContain("Watchious.Complications");
        output.ShouldNotContain("Watchious.GlanceCards");
        output.ShouldContain("languages: [sk]");
        output.ShouldContain("host: [Glance.swift;ControlIntents.g.swift]");
        output.ShouldContain("group: [group.com.example.app]");
        var extension = await ReadAsync("Glance", "Controls.swift");
        extension.ShouldContain("defaultValue: \"Week; now\"");
        extension.ShouldContain("defaultValue: \"50 % \\\"better\\\"\"");
        extension.ShouldContain("defaultValue: \"50 % more\"");
        extension.ShouldContain("symbol: \"bell.fill\",\n            offSymbol: \"moon.fill\"");
        extension.ShouldContain("symbol: \"sun.max\",\n            offSymbol: \"moon\"");
        extension.ShouldContain("""
            struct AppIntent_add_tap: AppIntent {
                static let persistentIdentifier = "add_tap"
                static let title = LocalizedStringResource("add_tap.title", defaultValue: "Add; a tap", table: "WatchiousAppIntents")
            """.ReplaceLineEndings("\n"));
        (await ReadAsync("controls", "ControlIntents.g.swift")).ShouldContain("await openWatchiousControl(\"/week?a=1;b=2\")");
        (await ReadAsync("Glance", "de.lproj/Localizable.strings")).ShouldContain("<string>Tippen</string>");
    }

    [Fact]
    public async Task Mistake_StopsEachBuild_WithItsCode()
    {
        // Arrange
        var project = WriteProject("""<WatchiousControlWidget Include="week" Title="Week" Icon="Calendar" />""");

        // Act
        var first = await MSBuildRun.StartAsync(project, "CoreCompile");
        var second = await MSBuildRun.StartAsync(project, "CoreCompile");

        // Assert
        foreach (var (exitCode, output) in new[] { first, second })
        {
            exitCode.ShouldBe(1, output);
            output.ShouldContain("App.proj : error WATCHIOUS046: Watchious: The WatchiousControlWidget week needs one of these: ");
        }
    }

    [Fact]
    public async Task ProjectWithoutControls_HasNothingOfThem()
    {
        // Arrange
        var project = WriteProject("""<WatchiousGlanceCard Include="today" Title="Today" /><WatchiousAppIntent Include="add_tap" Title="Add a tap" />""");

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadAppleWatch");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldNotContain("Watchious.ControlToggles");
        output.ShouldContain("host: [Glance.swift]");
        Directory.GetFiles(_folder, "Control*.swift", SearchOption.AllDirectories).ShouldBeEmpty();
        (await File.ReadAllTextAsync(Path.Combine(_folder, "obj", "watchious-glance", "glance.settings"), TestContext.Current.CancellationToken))
            .ShouldNotContain("app-intent=");
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("""UsesLocation="false" """, false)]
    [InlineData("""UsesLocation="true" """, true)]
    public async Task CardThatUsesThePlace_NeedsTheLocationsText_AndTellsTheAnalyzerAndTheExtension(string metadata, bool usesLocation)
    {
        // Arrange
        var project = WriteProject($"""
            <WatchiousGlanceCard Include="today" Title="Today" />
            <WatchiousGlanceCard Include="shop" Title="Shopping" {metadata}/>
            """);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadAppleWatch");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain(usesLocation ? "texts: [Location for a WatchiousGlanceCard with UsesLocation]" : "texts: [ for ]");
        output.ShouldContain(usesLocation ? "declarations: [NSWidgetWantsLocation]" : "declarations: []");
        var extension = await ReadAsync("Glance", "Info.plist");
        extension.Contains("NSWidgetWantsLocation", StringComparison.Ordinal).ShouldBe(usesLocation);
    }

    private Task<string> ReadAsync(params string[] path)
    {
        return File.ReadAllTextAsync(Path.Combine([_folder, "obj", "watchious-glance", .. path]), TestContext.Current.CancellationToken);
    }

    private string WriteProject(string items)
    {
        var root = HostCoverageTests.FindRepositoryRoot();
        var project = Path.Combine(_folder, "App.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <ApplicationId>com.example.app</ApplicationId>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <WatchiousDoctorTool>{Path.Combine(AppContext.BaseDirectory, "Watchious.Doctor.dll")}</WatchiousDoctorTool>
                <WatchiousWatchOSHostDirectory>{Path.Combine(root, "platforms", "watchOS", "Host")}/</WatchiousWatchOSHostDirectory>
                <_WatchiousDeclarationPlatform>watchOS</_WatchiousDeclarationPlatform>
              </PropertyGroup>
              <ItemGroup>
                <WatchiousWatchOSHostSource Include="Glance.swift" />
                {items}
              </ItemGroup>
              <Import Project="{Path.Combine(root, "src", "Watchious.Glance", "build", "Kebechet.Watchious.Glance.targets")}" />
              <Target Name="_WatchiousBuildDoctorTool" />
              <Target Name="_WatchiousFindLanguages" />
              <Target Name="CoreCompile" />
              <Target Name="ReadAppleWatch" DependsOnTargets="CoreCompile;_WatchiousFindLanguages;_WatchiousWriteGlance">
                <Message Importance="high" Text="[%(RuntimeHostConfigurationOption.Identity)=%(RuntimeHostConfigurationOption.Value)]" />
                <Message Importance="high" Text="languages: [@(_WatchiousFoundLanguage)]" />
                <Message Importance="high" Text="host: [@(WatchiousWatchOSHostSource->'%(Filename)%(Extension)')]" />
                <Message Importance="high" Text="group: [@(WatchiousAppGroup)]" />
                <Message Importance="high" Text="texts: [@(WatchiousRequiredUsageDescription) for @(WatchiousRequiredUsageDescription->'%(RequiredBy)')]" />
                <Message Importance="high" Text="declarations: [@(_WatchiousDeclaration)]" />
              </Target>
            </Project>
            """);
        return project;
    }
}
