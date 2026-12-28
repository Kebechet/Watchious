using System.Diagnostics;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// tools/write-declarations.py of the SDK, which writes a watch app's Info.plist and its entitlements.
public sealed class InfoPlistTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-infoplist").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    // watchOS writes CFBundleName into its question before a sign-in page. .NET for iOS would take the project's name for it.
    [Fact]
    public async Task AppsTitle_IsItsShortNameToo()
    {
        // Act
        await RunAsync("title\t\tIt's <Mine> & yours", "title\tde\tZähler");

        // Assert
        Read("Info.plist").ShouldContain("<key>CFBundleName</key>\n\t<string>It's &lt;Mine&gt; &amp; yours</string>");
        Read("Translations", "de.lproj", "InfoPlist.strings").ShouldContain("<key>CFBundleName</key>\n\t<string>Zähler</string>");
        Read("Translations", "de.lproj", "InfoPlist.strings").ShouldContain("<key>CFBundleDisplayName</key>\n\t<string>Zähler</string>");
    }

    [Fact]
    public async Task ShortName_OfTheAppsOwnInfoPlist_Wins()
    {
        // Arrange
        var own = Path.Combine(_folder, "Own.plist");
        await File.WriteAllTextAsync(
            own,
            """<?xml version="1.0" encoding="UTF-8"?><plist version="1.0"><dict><key>CFBundleName</key><string>Own</string></dict></plist>""",
            TestContext.Current.CancellationToken);

        // Act
        await RunAsync(["title\t\tCounter"], own);

        // Assert
        Read("Info.plist").ShouldContain("<key>CFBundleName</key>\n\t<string>Own</string>");
    }

    [Fact]
    public async Task AppWithoutATitle_KeepsTheProjectsName()
    {
        // Act
        await RunAsync("title\t\t");

        // Assert
        Read("Info.plist").ShouldNotContain("CFBundleName");
    }

    // Apple's capability is a list with the one text "Default".
    [Fact]
    public async Task SignInWithApple_IsAList()
    {
        // Act
        await RunAsync("title\t\tCounter", "entitlement\tcom.apple.developer.applesignin\t", "entitlement\tcom.apple.developer.healthkit\t");

        // Assert
        Read("Entitlements.plist").ShouldContain(
            "<key>com.apple.developer.applesignin</key>\n\t<array>\n\t\t<string>Default</string>\n\t</array>\n");
        Read("Entitlements.plist").ShouldContain("<key>com.apple.developer.healthkit</key>\n\t<true/>");
    }

    // Without a type, a tap on any Live Activity of the iPhone app opens the watch app.
    [Fact]
    public async Task LiveActivities_OpenTheAppWithThePageOfTheProject()
    {
        // Act
        await RunAsync("title\t\tCounter", "live-activity-route\t/workout\t");

        // Assert
        Read("Info.plist").ShouldContain("<key>WKSupportsLiveActivityLaunchAttributeTypes</key>\n\t<array/>");
        Read("Info.plist").ShouldContain("<key>WatchiousLiveActivityRoute</key>\n\t<string>/workout</string>");
    }

    [Fact]
    public async Task LiveActivity_OfOneType_IsNamedOnce()
    {
        // Act
        await RunAsync("title\t\tCounter", "live-activity-route\t/workout\t", "live-activity\tRunAttributes\t", "live-activity\tRunAttributes\t", "live-activity\tRestAttributes\t");

        // Assert
        Read("Info.plist").ShouldContain(
            "<key>WKSupportsLiveActivityLaunchAttributeTypes</key>\n\t<array>\n\t\t<string>RunAttributes</string>\n\t\t<string>RestAttributes</string>\n\t</array>");
    }

    [Fact]
    public async Task AppWithoutLiveActivities_SaysNothingOfThem()
    {
        // Act
        await RunAsync("title\t\tCounter");

        // Assert
        Read("Info.plist").ShouldNotContain("LiveActivity");
    }

    private Task RunAsync(params string[] declarations)
    {
        return RunAsync(declarations, ownInfoPlist: "");
    }

    private async Task RunAsync(string[] declarations, string ownInfoPlist)
    {
        var script = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "tools", "write-declarations.py");
        var file = Path.Combine(_folder, "declarations.txt");
        await File.WriteAllLinesAsync(file, declarations, TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo(
            OperatingSystem.IsWindows() ? "python" : "python3",
            [script, file, "App.csproj", GetPath("Info.plist"), GetPath("Entitlements.plist"), ownInfoPlist, "", GetPath("Translations")])
        {
            RedirectStandardError = true,
        };
        using var process = Process.Start(start)!;
        var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        process.ExitCode.ShouldBe(0, error);
    }

    private string Read(params string[] path)
    {
        return File.ReadAllText(GetPath(path));
    }

    private string GetPath(params string[] path)
    {
        return Path.Combine([_folder, .. path]);
    }
}
