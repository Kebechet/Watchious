using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// src/Watchious.Glance/build, with a project's WatchiousWatchFace items.
public sealed class WatchFaceBuildTests : IDisposable
{
    private const string Items = """
        <WatchiousComplication Include="taps" Title="Taps" Types="ShortText;RangedValue" />
        <WatchiousComplication Include="taps" Language="sk" Title="Ťuknutia" />
        <WatchiousWatchFace Include="Faces/50 % off" Title="Today; now" />
        <WatchiousWatchFace Include="Faces/50 % off" Language="de" Title="Heute; jetzt" />
        """;

    // Replaces the target that needs Android's tools.
    private const string BuiltFace = """
        <Target Name="_WatchiousBuildWatchFace" DependsOnTargets="_WatchiousDescribeWatchFace">
          <WriteLinesToFile File="$(_WatchiousWatchFaceDirectory)app-manifest.xml" Lines="&lt;receiver android:name=&quot;Face&quot; android:process=&quot;:glance&quot; /&gt;" Overwrite="true" />
        </Target>
        """;

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-face-build").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Face_GoesIntoTheAppsAssetsAndManifest()
    {
        // Arrange
        var project = WriteProject(Items, BuiltFace);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadWearOS");

        // Assert
        exitCode.ShouldBe(0, output);
        output.Replace('\\', '/').ShouldContain("asset: [default_watchface.apk as Assets/default_watchface.apk]");
        output.ShouldContain("overlay: [WatchFace.AndroidManifest.xml]");
        output.ShouldContain("""application: [<receiver android:name="Face" android:process=":glance" />""");
        output.ShouldContain("[Watchious.WatchFace=4]");
        output.ShouldContain("languages: [de;sk]");
        var settings = await ReadSettingsAsync();
        settings.ShouldContain("title=Today; now");
        settings.ShouldContain("title=Heute; jetzt\tde");
        settings.ShouldContain("complication=taps\t\tShortText+RangedValue");
        settings.ShouldContain($"folder={Path.Combine(_folder, "Faces", "50 % off")}");
        settings.ShouldContain("version-code=3");
        settings.ShouldContain("version-name=1.2; beta");
        settings.ShouldContain("format-version=4");
        settings.ShouldContain("neutral-language=en");
        settings.ShouldContain("key-store=my;key.keystore");
        settings.ShouldNotContain(line => line.Contains("secret", StringComparison.Ordinal));
        settings.ShouldNotContain(line => line.StartsWith("validator=", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ProjectsOwnChoices_ReachTheTool()
    {
        // Arrange
        var project = WriteProject("""<WatchiousWatchFace Include="Face" Title="Today" FormatVersion="5" />""", BuiltFace);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadWearOS", "-p:NeutralLanguage=sk", "-p:WatchiousWatchFaceValidator=my validator.jar", "-p:ApplicationVersion=", "-p:ApplicationDisplayVersion=");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("[Watchious.WatchFace=5]");
        var settings = await ReadSettingsAsync();
        settings.ShouldContain("format-version=5");
        settings.ShouldContain("neutral-language=sk");
        settings.ShouldContain("validator=my validator.jar");
        settings.ShouldContain("version-code=1");
        settings.ShouldContain("version-name=1");
    }

    // An Application class in C# fails in a process without .NET.
    [Theory]
    [InlineData("android.app.Application", true)]
    [InlineData("crc64.MyApplication", false)]
    public async Task Receiver_IsInTheAppsOwnProcess_WithAnApplicationClassInCSharp(string application, bool isApart)
    {
        // Arrange
        var project = WriteProject(Items, BuiltFace);
        Directory.CreateDirectory(Path.Combine(_folder, "obj"));
        await File.WriteAllTextAsync(Path.Combine(_folder, "obj", "AndroidManifest.xml"),
            $"""<manifest xmlns:android="http://schemas.android.com/apk/res/android"><application android:name="{application}" /></manifest>""", TestContext.Current.CancellationToken);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadWearOS");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain(isApart ? """<receiver android:name="Face" android:process=":glance" />""" : """<receiver android:name="Face" />""");
    }

    [Theory]
    [InlineData("""<WatchiousWatchFace Include="One" Title="One" /><WatchiousWatchFace Include="Two" Title="Two" />""", "an app has one watch face")]
    [InlineData("""<WatchiousWatchFace Include="One" Title="One" /><WatchiousWatchFace Include="Two" Language="sk" Title="Dva" />""", "an app has one watch face")]
    [InlineData("""<WatchiousWatchFace Include="One" Language="sk" Title="Jeden" />""", "an app has one watch face")]
    [InlineData("""<WatchiousWatchFace Include="One" />""", "the WatchiousWatchFace needs a Title")]
    [InlineData("""<WatchiousWatchFace Include="One" Title="One" /><WatchiousWatchFace Include="One" Language="sk" />""", "the WatchiousWatchFace needs a Title")]
    [InlineData("""<WatchiousWatchFace Include="One" Title="One" FormatVersion="Wear OS 6" />""", "is a version of the Watch Face Format, such as 4, not Wear OS 6.")]
    [InlineData("""<WatchiousWatchFace Include="Nowhere" Title="One" />""", "the WatchiousWatchFace needs the file raw/watchface.xml in the folder ")]
    public async Task Mistake_StopsEachBuild_WithItsCode(string items, string problem)
    {
        // Arrange
        var project = WriteProject(items, string.Empty);

        // Act
        var first = await MSBuildRun.StartAsync(project, "ReadWearOS");
        var second = await MSBuildRun.StartAsync(project, "ReadWearOS");

        // Assert
        foreach (var (exitCode, output) in new[] { first, second })
        {
            exitCode.ShouldBe(1, output);
            output.ShouldContain("App.proj : error WATCHIOUS047: Watchious: ");
            output.ShouldContain(problem);
        }
    }

    [Fact]
    public async Task ToolThatEndsWithoutAnError_StopsTheBuildToo()
    {
        // Arrange
        var project = WriteProject(Items, string.Empty);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadWearOS", $"-p:WatchiousDoctorTool={Path.Combine(_folder, "Nowhere.dll")}");

        // Assert
        exitCode.ShouldBe(1, output);
        output.ShouldContain("App.proj : error WATCHIOUS047: Watchious: the tool that builds the app's watch face failed with exit code 1.");
    }

    // C# reads there whether the project has a face, on an Apple Watch and in the preview too.
    [Theory]
    [InlineData("watchOS")]
    [InlineData("")]
    public async Task OtherPlatform_BuildsNoFace(string platform)
    {
        // Arrange
        var project = WriteProject(Items, string.Empty);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadWearOS", $"-p:_WatchiousDeclarationPlatform={platform}");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("asset: []");
        output.ShouldContain("overlay: []");
        output.ShouldContain("application: []");
        output.ShouldContain("[Watchious.WatchFace=4]");
        File.Exists(Path.Combine(_folder, "obj", "watchious-glance", "face.settings")).ShouldBeFalse();
    }

    [Fact]
    public async Task ProjectWithoutAFace_HasNothingOfIt()
    {
        // Arrange
        var project = WriteProject("""<WatchiousComplication Include="taps" Title="Taps" Types="ShortText" />""", string.Empty);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "ReadWearOS");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain("asset: []");
        output.ShouldContain("overlay: []");
        output.ShouldNotContain("Watchious.WatchFace");
        output.ShouldNotContain("default_watchface");
    }

    private Task<string[]> ReadSettingsAsync()
    {
        return File.ReadAllLinesAsync(Path.Combine(_folder, "obj", "watchious-glance", "face.settings"), TestContext.Current.CancellationToken);
    }

    private string WriteProject(string items, string targets)
    {
        var root = HostCoverageTests.FindRepositoryRoot();
        var project = Path.Combine(_folder, "App.proj");
        File.WriteAllText(project, $"""
            <Project>
              <PropertyGroup>
                <ApplicationId>com.example.app</ApplicationId>
                <ApplicationVersion>3</ApplicationVersion>
                <ApplicationDisplayVersion>1.2; beta</ApplicationDisplayVersion>
                <IntermediateOutputPath>obj/</IntermediateOutputPath>
                <MonoAndroidAssetsPrefix>Assets</MonoAndroidAssetsPrefix>
                <WatchiousDoctorTool>{Path.Combine(AppContext.BaseDirectory, "Watchious.Doctor.dll")}</WatchiousDoctorTool>
                <WatchiousImagesTool>{Path.Combine(AppContext.BaseDirectory, "Watchious.Images.dll")}</WatchiousImagesTool>
                <_WatchiousDeclarationPlatform>Wear OS</_WatchiousDeclarationPlatform>
              </PropertyGroup>
              <ItemGroup>
                {items}
              </ItemGroup>
              <Import Project="{Path.Combine(root, "src", "Watchious.Glance", "build", "Kebechet.Watchious.Glance.targets")}" />
              <Target Name="_WatchiousBuildDoctorTool" />
              <Target Name="_WatchiousBuildImagesTool" />
              <Target Name="_WatchiousFindLanguages" />
              <Target Name="CoreCompile" />
              <Target Name="_ComputeAndroidAssetsPaths" />
              <Target Name="_WatchiousWriteManifestOverlay" />
              <Target Name="_GetJavaPlatformJar" />
              <Target Name="_GetAndroidPackageName">
                <PropertyGroup>
                  <_AndroidPackage>$(ApplicationId)</_AndroidPackage>
                </PropertyGroup>
              </Target>
              <Target Name="_ResolveAndroidSigningKey">
                <PropertyGroup>
                  <_ApkKeyStore>my%3Bkey.keystore</_ApkKeyStore>
                  <_ApkStorePass>secret</_ApkStorePass>
                  <_ApkKeyPass>secret</_ApkKeyPass>
                </PropertyGroup>
              </Target>
              {targets}
              <Target Name="ReadWearOS" DependsOnTargets="CoreCompile;_WatchiousFindLanguages;_ComputeAndroidAssetsPaths;_WatchiousWriteManifestOverlay">
                <Message Importance="high" Text="[%(RuntimeHostConfigurationOption.Identity)=%(RuntimeHostConfigurationOption.Value)]" />
                <Message Importance="high" Text="languages: [@(_WatchiousFoundLanguage)]" />
                <Message Importance="high" Text="asset: [@(AndroidAsset->'%(Filename)%(Extension) as %(Link)')]" />
                <Message Importance="high" Text="overlay: [@(AndroidManifestOverlay->'%(Filename)%(Extension)')]" />
                <Message Importance="high" Text="application: [$(_WatchiousManifestApplication.Trim())]" />
              </Target>
            </Project>
            """);
        return project;
    }
}
