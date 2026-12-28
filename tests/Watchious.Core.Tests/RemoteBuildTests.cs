using System.Formats.Tar;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// What a watchOS build on a remote Mac sends there (Watchious.Sdk.watchOS.Remote.targets), with a folder as the Mac.
public sealed class RemoteBuildTests : IDisposable
{
    private const string GitBash = @"C:\Program Files\Git\bin\bash.exe";

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-remote").FullName;
    private readonly string _project;

    public RemoteBuildTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !File.Exists(GitBash), "The stand-in for the Mac needs Git's bash on Windows.");
        _project = Path.Combine(_folder, "source", "src", "App", "App.proj");
        var sdk = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk");
        var bash = OperatingSystem.IsWindows() ? GitBash : "bash";
        Write("Directory.Build.props", "<Project />");
        Write("src/App/App.proj", $"""
            <Project>
              <PropertyGroup>
                <Configuration Condition="'$(Configuration)' == ''">Debug</Configuration>
                <TargetFramework>net10.0-watchos</TargetFramework>
                <BaseIntermediateOutputPath>obj/</BaseIntermediateOutputPath>
                <IntermediateOutputPath>obj/$(Configuration)/net10.0-watchos/</IntermediateOutputPath>
                <WatchiousToolsDirectory>{sdk}/tools/</WatchiousToolsDirectory>
                <WatchiousRemoteMac>me@mac</WatchiousRemoteMac>
                <WatchiousRemoteDirectory>it's here</WatchiousRemoteDirectory>
                <WatchiousRemoteDotnet>~/dotnet</WatchiousRemoteDotnet>
              </PropertyGroup>
              <Target Name="Clean" />
              <Target Name="Rebuild" DependsOnTargets="Clean;_WatchiousBuildOnRemoteMac" />
              <Import Project="{sdk}/build/Watchious.Sdk.watchOS.Remote.targets" />
              <PropertyGroup>
                <_WatchiousSsh>"{bash}" "{_folder.Replace('\\', '/')}/ssh.sh"</_WatchiousSsh>
              </PropertyGroup>
            </Project>
            """);
        Write("src/App/HomePage.razor", "<Label>Home</Label>");
        Write("src/App/Program.cs", "// Starts the app");
        File.WriteAllText(Path.Combine(_folder, "ssh.sh"), """
            export HOME="$(cd "$(dirname "$0")/mac" && pwd)"
            cd
            exec bash -c "$1"

            """.ReplaceLineEndings("\n"));
        Directory.CreateDirectory(Mac);
        File.WriteAllText(Path.Combine(Mac, "dotnet"), "mkdir -p bin obj; echo built > bin/app; echo built > obj/app\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(Path.Combine(Mac, "dotnet"), UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    private string Mac => Path.Combine(_folder, "mac");

    private string MacSource => Path.Combine(Mac, "it's here");

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task Builds_SendWhatChanged()
    {
        // Arrange
        Write("src/App/bin/old.dll", "");
        Write("module/build/tmp/log.txt", "");
        Write("module/build/module.targets", "<Project />");
        Write("src/cabin/Cabin.cs", "// Ends like bin");

        // Act, Assert
        (await BuildAsync()).ShouldContain("Watchious: sent all 6 files (me@mac)");
        ShouldHaveTheSameSources();
        File.Exists(Path.Combine(MacSource, "module", "build", "tmp", "log.txt")).ShouldBeFalse();
        File.Exists(Path.Combine(MacSource, "src", "App", "bin", "old.dll")).ShouldBeFalse();

        (await BuildAsync()).ShouldContain("Watchious: none of the 6 files has changed (me@mac)");
        (await BuildAsync("-p:Configuration=Release")).ShouldContain("Watchious: none of the 6 files has changed (me@mac)");

        Write("src/App/HomePage.razor", "<Label>At home</Label>");
        (await BuildAsync()).ShouldContain("Watchious: sent 1 of 6 files, and deleted 0 (me@mac)");
        ReadArchive().ShouldBe([".watchious-files", "src/App/HomePage.razor"]);
        ShouldHaveTheSameSources();

        File.Delete(Path.Combine(_folder, "source", "src", "App", "Program.cs"));
        (await BuildAsync()).ShouldContain("Watchious: sent 0 of 5 files, and deleted 1 (me@mac)");
        ShouldHaveTheSameSources();
        File.Exists(Path.Combine(MacSource, "src", "App", "bin", "app")).ShouldBeTrue();

        (await BuildAsync(target: "Rebuild")).ShouldContain("Watchious: sent all 5 files (me@mac)");
        ShouldHaveTheSameSources();

        (await BuildAsync("-p:WatchiousRemoteDirectory=elsewhere")).ShouldContain("Watchious: sent all 5 files (me@mac)");
        ReadSources(Path.Combine(Mac, "elsewhere")).ShouldBe(ReadSources(Path.Combine(_folder, "source")));
    }

    [Fact]
    public async Task Names_ArriveAsTheyAre()
    {
        // Arrange
        await BuildAsync();
        var longPath = $"src/App/{string.Join('/', Enumerable.Repeat("a folder with a long name", 4))}/Stránka.razor";
        string[] files = ["src/App/Ľščť ž.razor", "src/App/Ελλ اليوم 🏃.razor", "src/App/-rf", "src/App/It's $HOME; 100%20, `x` (1).cs", longPath];
        foreach (var file in files)
        {
            Write(file, file);
        }

        // Act
        var output = await BuildAsync();

        // Assert
        output.ShouldContain("Watchious: sent 5 of 9 files, and deleted 0 (me@mac)");
        ShouldHaveTheSameSources();
    }

    [Fact]
    public async Task FolderThatBecomesAFile_AndBack_Arrive()
    {
        // Arrange
        Write("src/App/Pages/Week/WeekPage.razor", "<Label>Week</Label>");
        await BuildAsync();
        Directory.Delete(Path.Combine(_folder, "source", "src", "App", "Pages"), recursive: true);
        Write("src/App/Pages", "one file");

        // Act, Assert
        (await BuildAsync()).ShouldContain("Watchious: sent 1 of 5 files, and deleted 1 (me@mac)");
        ShouldHaveTheSameSources();

        File.Delete(Path.Combine(_folder, "source", "src", "App", "Pages"));
        Write("src/App/Pages/DayPage.razor", "<Label>Day</Label>");
        (await BuildAsync()).ShouldContain("Watchious: sent 1 of 5 files, and deleted 1 (me@mac)");
        ShouldHaveTheSameSources();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FolderThatAnotherComputerSentTo_GetsEverything(bool isChanged)
    {
        // Arrange
        await BuildAsync();
        File.WriteAllText(Path.Combine(MacSource, ".watchious-upload"), "of another computer\n");
        File.WriteAllText(Path.Combine(MacSource, "src", "App", "Program.cs"), "// Another version");
        if (isChanged)
        {
            Write("src/App/HomePage.razor", "<Label>At home</Label>");
        }

        // Act
        var output = await BuildAsync();

        // Assert
        output.ShouldContain("Watchious: sent all 4 files (me@mac)");
        ShouldHaveTheSameSources();
    }

    [Fact]
    public async Task UploadThatBrokeOff_IsFollowedByAWholeOne()
    {
        // Arrange
        await BuildAsync();
        var obstacle = Path.Combine(MacSource, ".watchious-synced.new");
        Directory.CreateDirectory(Path.Combine(obstacle, "folder"));
        Write("src/App/HomePage.razor", "<Label>At home</Label>");

        // Act
        var broken = await MSBuildRun.StartAsync(_project, "_WatchiousBuildOnRemoteMac");
        var hasId = File.Exists(Path.Combine(MacSource, ".watchious-upload"));
        Directory.Delete(obstacle, recursive: true);
        var output = await BuildAsync();

        // Assert
        broken.ExitCode.ShouldNotBe(0);
        hasId.ShouldBeFalse();
        output.ShouldContain("Watchious: sent all 4 files (me@mac)");
        ShouldHaveTheSameSources();
    }

    // WatchiousScreenshots brings back only the pictures that are newer than it.
    [Fact]
    public async Task BuildWithoutAnUpload_LeavesTheTimeOfItsStart()
    {
        // Arrange
        await BuildAsync();
        var started = Path.Combine(MacSource, ".watchious-started");
        var earlier = DateTime.UtcNow.AddHours(-1);
        File.SetLastWriteTimeUtc(started, earlier);

        // Act
        await BuildAsync();

        // Assert
        File.GetLastWriteTimeUtc(started).ShouldBeInRange(earlier.AddMinutes(30), File.GetLastWriteTimeUtc(Path.Combine(MacSource, "src", "App", "bin", "app")));
    }

    [Fact]
    public async Task DamagedManifest_IsFollowedByAWholeUpload()
    {
        // Arrange
        await BuildAsync();
        var manifest = Path.Combine(Path.GetDirectoryName(_project)!, "obj", "watchious-upload.txt");
        File.WriteAllText(manifest, File.ReadAllText(manifest)[..^30]);

        // Act
        var output = await BuildAsync();

        // Assert
        output.ShouldContain("Watchious: sent all 4 files (me@mac)");
    }

    [Fact]
    public async Task FileThatAnotherProgramWrites_IsSent()
    {
        // Arrange
        Write("src/App/server.log", "started");
        using var log = new FileStream(Path.Combine(_folder, "source", "src", "App", "server.log"), FileMode.Append, FileAccess.Write, FileShare.Read);

        // Act
        var output = await BuildAsync();

        // Assert
        output.ShouldContain("Watchious: sent all 5 files (me@mac)");
        File.ReadAllText(Path.Combine(MacSource, "src", "App", "server.log")).ShouldBe("started");
    }

    [Fact]
    public async Task Link_StaysALink()
    {
        // Arrange
        Assert.SkipWhen(OperatingSystem.IsWindows(), "On Windows only an administrator or a developer mode may make links.");
        Write("shared/Colors.cs", "// Colors");
        var target = $"../../{new string('a', 120)}";
        Directory.CreateSymbolicLink(Path.Combine(_folder, "source", "src", "App", "Shared"), "../../shared");
        File.CreateSymbolicLink(Path.Combine(_folder, "source", "src", "App", "missing"), target);

        // Act
        await BuildAsync();
        var output = await BuildAsync();

        // Assert
        output.ShouldContain("Watchious: none of the 7 files has changed (me@mac)");
        new FileInfo(Path.Combine(MacSource, "src", "App", "Shared")).LinkTarget.ShouldBe("../../shared");
        new FileInfo(Path.Combine(MacSource, "src", "App", "missing")).LinkTarget.ShouldBe(target);
    }

    private async Task<string> BuildAsync(string argument = "-v:m", string target = "_WatchiousBuildOnRemoteMac")
    {
        var (exitCode, output) = await MSBuildRun.StartAsync(_project, target, argument);
        exitCode.ShouldBe(0, output);
        return output;
    }

    private void Write(string path, string text)
    {
        var file = Path.Combine(_folder, "source", path);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        File.WriteAllText(file, text);
    }

    private List<string> ReadArchive()
    {
        using var archive = File.OpenRead(Path.Combine(Path.GetDirectoryName(_project)!, "obj", "Debug", "net10.0-watchos", "watchious-sources.tar"));
        using var reader = new TarReader(archive);
        var names = new List<string>();
        for (var entry = reader.GetNextEntry(); entry is not null; entry = reader.GetNextEntry())
        {
            names.Add(entry.Name.Replace("./", ""));
        }

        return names;
    }

    private void ShouldHaveTheSameSources()
    {
        ReadSources(MacSource).ShouldBe(ReadSources(Path.Combine(_folder, "source")));
    }

    private static List<string> ReadSources(string folder)
    {
        return Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
            .Select(file => $"{Path.GetRelativePath(folder, file).Replace('\\', '/')}: {File.ReadAllText(file)}")
            .Where(file => !file.Contains("/bin/") && !file.Contains("/obj/") && !file.Contains("/tmp/") && !file.StartsWith(".watchious-", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
    }
}
