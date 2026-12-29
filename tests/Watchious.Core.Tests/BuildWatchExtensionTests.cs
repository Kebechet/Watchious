using System.Diagnostics;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// build-watch-extension.sh up to its compile, with stand-ins for the Mac's tools. The rest of the script needs a real Mac.
public sealed class BuildWatchExtensionTests : IDisposable
{
    private const string GitBash = @"C:\Program Files\Git\bin\bash.exe";
    private const int StoppedAfterCompiling = 3;

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-extension").FullName.Replace('\\', '/');

    public BuildWatchExtensionTests()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows() && !File.Exists(GitBash), "The script needs Git's bash on Windows.");
        Write("project/Widgets/Steps.swift", "import WidgetKit\n");
        WriteTool("xcrun", $$"""
            while [ "${1:-}" = --sdk ]; do shift 2; done
            case "${1:-} ${2:-}" in
                "strip -S") exit {{StoppedAfterCompiling}} ;;
                "swiftc -target") touch Widgets-1.abi.json ;;
                *) echo 27.2 ;;
            esac
            """);
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    // Xcode 27.0's compiler writes a file into the folder that it runs in: https://github.com/Kebechet/Watchious/issues/456
    [Fact]
    public async Task Compile_LeavesNothingInTheProject()
    {
        // Arrange
        var script = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "tools", "build-watch-extension.sh").Replace('\\', '/');
        var start = new ProcessStartInfo(OperatingSystem.IsWindows() ? GitBash : "bash", [script])
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            WorkingDirectory = $"{_folder}/project",
        };
        start.Environment["PATH"] = $"{_folder}/tools{Path.PathSeparator}{start.Environment["PATH"]}";
        start.Environment["WATCHIOUS_EXTENSION"] = $"{_folder}/project/Widgets";
        start.Environment["WATCHIOUS_EXTENSION_NAME"] = "Widgets";
        start.Environment["WATCHIOUS_BUNDLE_ID"] = "com.example.app.watchkitapp.Widgets";
        start.Environment["WATCHIOUS_SDK_NAME"] = "watchos";
        start.Environment["WATCHIOUS_MIN_OS"] = "27.0";
        start.Environment["WATCHIOUS_CONFIGURATION"] = "Release";
        start.Environment["WATCHIOUS_WORK_DIR"] = $"{_folder}/project/obj/Widgets/";
        start.Environment["WATCHIOUS_OUTPUT"] = $"{_folder}/project/obj/Widgets.appex";

        // Act
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        // Assert
        process.ExitCode.ShouldBe(StoppedAfterCompiling, await output + error);
        Directory.GetFiles($"{_folder}/project").ShouldBeEmpty();
        File.Exists($"{_folder}/project/obj/Widgets/Widgets-1.abi.json").ShouldBeTrue();
    }

    private string Write(string name, string content)
    {
        var path = $"{_folder}/{name}";
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content.ReplaceLineEndings("\n"));
        return path;
    }

    private void WriteTool(string name, string script)
    {
        var path = Write($"tools/{name}", $"#!/usr/bin/env bash\n{script}\n");
        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(path, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }
}
