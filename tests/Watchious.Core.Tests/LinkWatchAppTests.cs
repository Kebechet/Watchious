using System.Diagnostics;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// link-watch-app.sh, with stand-ins for the Mac's tools that write down what they are called with.
public sealed class LinkWatchAppTests : IDisposable
{
    // Of any other content the relabelling tool changes nothing, so a test can tell the libraries apart.
    private const string One = "one";
    private const string Two = "two";

    private static readonly string Tools = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "tools").Replace('\\', '/');

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-link").FullName.Replace('\\', '/');

    public LinkWatchAppTests()
    {
        ScriptStart.SkipWithoutBash();
        Write("host/host.c", "");
        Write("host/Watchious.h", "");
        Write("host/Host.swift", "");
        Write("inputs.txt", $"{Write("app/App.o", "")}\n");
        Write("flags.txt", "");
        Write("frameworks.txt", "");
        Write("libraries.txt", "");
        Write("sources.txt", "");
        foreach (var framework in (string[])["CoreMotion", "SwiftUI", "Security"])
        {
            Directory.CreateDirectory($"{_folder}/sdk/System/Library/Frameworks/{framework}.framework");
        }

        WriteTool("xcrun", """
            while [ "${1:-}" = --sdk ]; do shift 2; done
            case "${1:-} ${2:-}" in
                "--show-sdk-path ") echo "$STAND_IN/sdk"; exit ;;
                "--show-sdk-version ") echo 27.2; exit ;;
                "--show-sdk-build-version "|"swiftc --version") echo 24A1; exit ;;
            esac
            for argument in "$@"; do printf '%s\n' "$argument"; done >> "$STAND_IN/$1.txt"
            if [ "$2" = -c ]; then touch host.o; fi
            while [ $# -gt 0 ]; do
                if [ "$1" = -o ]; then touch "$2"; fi
                shift
            done
            """);
        WriteTool("sysctl", "echo 8");
        if (OperatingSystem.IsWindows())
        {
            WriteTool("python3", "exec python \"$@\"");
        }
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public async Task SettingsOfALibrary_ReachTheLinker()
    {
        // Arrange
        Write("libraries.txt", $"{Write("libs/libsensor.a", One)}|true|CoreMotion UIKit|SwiftUI|-ObjC -lsqlite3 -Wl,-u,_one \"-framework\" Security\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments.ShouldContain($" -Xlinker -force_load -Xlinker {_folder}/work/native/libsensor.a ");
        arguments.ShouldContain(" -framework CoreMotion ");
        arguments.ShouldContain(" -Xlinker -weak_framework -Xlinker SwiftUI ");
        arguments.ShouldContain(" -Xlinker -ObjC -lsqlite3 -Xlinker -u -Xlinker _one ");
        arguments.ShouldContain(" -framework Security ");
        arguments.ShouldNotContain("UIKit");
    }

    [Fact]
    public async Task LibraryWithoutSettings_IsOnlyLinked()
    {
        // Arrange
        Write("libraries.txt", $"{Write("libs/libsensor.a", One)}||||\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments.ShouldContain($"/App.o {_folder}/work/native/libsensor.a ");
        arguments.ShouldNotContain("force_load");
    }

    [Fact]
    public async Task Frameworks_AreLinkedWeaklyWhereTheyCanBeMissing()
    {
        // Arrange
        Write("frameworks.txt", "CoreMotion|\nSwiftUI|True\nUIKit|true\nSecurity|false\nSecurity|\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments.ShouldContain(" -framework CoreMotion -framework Security -Xlinker -weak_framework -Xlinker SwiftUI ");
        arguments.ShouldNotContain("UIKit");
    }

    [Fact]
    public async Task StartRuntime_IsLinkedOnceAsTheBuildCheckedIt()
    {
        // Arrange
        Write("host/StartRuntime.c", "");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments.Split(' ').Where(argument => argument.Contains("StartRuntime")).ShouldBe([$"{_folder}/start-up/StartRuntime.o"]);
    }

    // Such as those of two packages, or of one that has another one's library too. The Mac's file names don't differ by their case.
    [Fact]
    public async Task LibrariesWithTheSameName_AreAllLinked()
    {
        // Arrange
        var first = Write("one/libsensor.a", One);
        var second = Write("two/libSensor.a", Two);
        Write("libraries.txt", $"{first}|true|||\n{second}|true|||\n{second}|true|||\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        var linked = arguments.Split(' ').Where(argument => argument.EndsWith(".a")).ToList();
        linked.Count.ShouldBe(2);
        linked.Select(File.ReadAllText).ShouldBe([One, Two]);
    }

    [Fact]
    public async Task SourcesWithTheSameName_AreAllLinked()
    {
        // Arrange
        Write("sources.txt", $"{Write("package/host.c", "")}\n{Write("package/Extra.swift", "")}\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments.Split(' ').Count(argument => argument.Contains("/host/c/")).ShouldBe(2);
        (await ReadAsync("swiftc.txt")).ShouldContain("/package/Extra.swift");
    }

    // As .NET for iOS passes its own ones and those of the project's LinkerArgument items.
    [Theory]
    [InlineData("-ObjC", "-Xlinker -ObjC")]
    [InlineData("-Xlinker|-ld_classic", "-Xlinker -ld_classic")]
    [InlineData("-u_one|-u|_two", "-Xlinker -u -Xlinker _one -Xlinker -u -Xlinker _two")]
    [InlineData("-Wl,-framework,Security", "-framework Security")]
    [InlineData("-framework|Security", "-framework Security")]
    [InlineData("-weak_framework|Security", "-Xlinker -weak_framework -Xlinker Security")]
    [InlineData("-framework|UIKit", "")]
    [InlineData("-Wl,-framework,UIKit", "")]
    [InlineData("-lstdc++|-lz|-lz", "-lc++ -lz")]
    [InlineData("-exported_symbols_list|obj/symbols.list|-dead_strip|-L/iphone/lib", "")]
    [InlineData("-sectcreate|__TEXT|__notes|notes.txt", "-Xlinker -sectcreate -Xlinker __TEXT -Xlinker __notes -Xlinker notes.txt")]
    public async Task Flags_AreOnesOfSwiftc(string flags, string expected)
    {
        // Arrange
        Write("flags.txt", flags.Replace('|', '\n') + "\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments[(arguments.IndexOf("/App.o ", StringComparison.Ordinal) + 7)..arguments.IndexOf("-Xlinker -e ", StringComparison.Ordinal)].Trim().ShouldBe(expected);
    }

    [Fact]
    public async Task LibraryThatAFlagForces_IsForTheWatchToo()
    {
        // Arrange
        Write("flags.txt", $"-force_load\n{Write("libs/libsensor.a", One)}\n");

        // Act
        var arguments = await LinkAsync();

        // Assert
        arguments.ShouldContain($" -Xlinker -force_load -Xlinker {_folder}/work/native/libsensor.a ");
    }

    // With what .NET for iOS makes of the project's items.
    [Fact]
    public async Task Project_SaysWhatEachLibraryNeeds()
    {
        // Arrange
        var project = Write("App.proj", $"""
            <Project>
              <PropertyGroup>
                <TargetFramework>net10.0-watchos</TargetFramework>
                <_LinkNativeExecutableDependsOn>Items</_LinkNativeExecutableDependsOn>
              </PropertyGroup>
              <Import Project="{Tools}/../build/Watchious.Sdk.watchOS.targets" />
              <PropertyGroup>
                <_WatchiousWorkDirectory>{_folder}/obj/</_WatchiousWorkDirectory>
              </PropertyGroup>
              <Target Name="_WatchiousGenerateHostExtensions" />
              <Target Name="_WatchiousGenerateNativeViews" />
              <Target Name="Items">
                <ItemGroup>
                  <_BindingLibraryLinkWith Include="libs/libbinding.a" ForceLoad="true" />
                  <_BindingLibraryFrameworks Include="SwiftUI" IsWeak="true" />
                  <_NativeExecutableFrameworks Include="Security" />
                  <_NativeReferences Include="libs/libsensor.a" Kind="Static" ForceLoad="$(IsForced)" Frameworks="CoreMotion Security" WeakFrameworks="SwiftUI" LinkerFlags="-ObjC -lsqlite3" />
                  <_NativeReferences Include="libs/Phone.framework" Kind="Framework" />
                </ItemGroup>
              </Target>
            </Project>
            """);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "_WatchiousWriteLinkInputs");
        var written = File.GetLastWriteTimeUtc($"{_folder}/obj/link-libraries.txt");
        await MSBuildRun.StartAsync(project, "_WatchiousWriteLinkInputs");
        var writtenAgain = File.GetLastWriteTimeUtc($"{_folder}/obj/link-libraries.txt");
        await MSBuildRun.StartAsync(project, "_WatchiousWriteLinkInputs", "-p:IsForced=true");

        // Assert
        exitCode.ShouldBe(0, output);
        writtenAgain.ShouldBe(written);
        (await File.ReadAllLinesAsync($"{_folder}/obj/link-libraries.txt", TestContext.Current.CancellationToken)).Select(line => line[(line.LastIndexOfAny(['/', '\\']) + 1)..])
            .ShouldBe(["libbinding.a|true|||", "libsensor.a|true|CoreMotion Security|SwiftUI|-ObjC -lsqlite3"]);
        (await File.ReadAllLinesAsync($"{_folder}/obj/link-frameworks.txt", TestContext.Current.CancellationToken)).ShouldBe(["Security|", "SwiftUI|true"]);
    }

    // What the last call of swiftc got, with a space before and after each argument.
    private async Task<string> LinkAsync()
    {
        var start = ScriptStart.Create($"{Tools}/link-watch-app.sh", $"{_folder}/tools");
        start.Environment["STAND_IN"] = _folder;
        start.Environment["WATCHIOUS_SDK_NAME"] = "watchos";
        start.Environment["WATCHIOUS_MIN_OS"] = "27.0";
        start.Environment["WATCHIOUS_HOST_DIR"] = $"{_folder}/host";
        start.Environment["WATCHIOUS_TOOLS_DIR"] = $"{Tools}/";
        start.Environment["WATCHIOUS_WORK_DIR"] = $"{_folder}/work";
        start.Environment["WATCHIOUS_OUTPUT"] = $"{_folder}/out/App";
        start.Environment["WATCHIOUS_START_UP_OBJECT"] = $"{_folder}/start-up/StartRuntime.o";
        start.Environment["WATCHIOUS_INPUTS_FILE"] = $"{_folder}/inputs.txt";
        start.Environment["WATCHIOUS_LIBRARIES_FILE"] = $"{_folder}/libraries.txt";
        start.Environment["WATCHIOUS_FLAGS_FILE"] = $"{_folder}/flags.txt";
        start.Environment["WATCHIOUS_FRAMEWORKS_FILE"] = $"{_folder}/frameworks.txt";
        start.Environment["WATCHIOUS_EXTRA_SOURCES_FILE"] = $"{_folder}/sources.txt";
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        process.ExitCode.ShouldBe(0, await output + error);
        var calls = await ReadAsync("swiftc.txt");
        return calls[calls.LastIndexOf(" swiftc ", StringComparison.Ordinal)..];
    }

    private async Task<string> ReadAsync(string name)
    {
        return $" {string.Join(' ', await File.ReadAllLinesAsync($"{_folder}/{name}", TestContext.Current.CancellationToken))} ";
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
