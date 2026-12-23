using System.Diagnostics;
using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// The callbacks that a host gives to optional packages: WatchiousHostExtension on watchOS, IWatchiousActivityExtension on
// Wear OS. Android and Swift code doesn't run here, so what the hosts call is read from their sources.
public sealed partial class HostExtensionTests
{
    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();

    [Fact]
    public void WatchOSHost_CallsEveryFunctionOfItsExtensions()
    {
        // Arrange
        var host = Path.Combine(Root, "platforms", "watchOS", "Host");
        var extensions = File.ReadAllText(Path.Combine(host, "HostExtensions.swift")).ReplaceLineEndings("\n");
        var protocols = SwiftProtocol().Matches(extensions).Select(match => match.Value).ToList();
        var functions = protocols.SelectMany(protocol => SwiftFunction().Matches(protocol)).Select(match => match.Groups[1].Value).ToList();
        var calls = string.Join('\n', Directory.GetFiles(host, "*.swift").Select(File.ReadAllText));

        // Act
        var missing = functions.Where(function => !Regex.IsMatch(calls, $@"(\$0|hostExtension)\.{function}\(")).ToList();

        // Assert
        protocols.Count.ShouldBe(3);
        functions.Count.ShouldBe(10);
        missing.ShouldBeEmpty("the watchOS host never calls these functions of its extensions");
    }

    [Fact]
    public void WearOSActivity_CallsEveryMethodOfItsExtensions()
    {
        // Arrange
        var host = Path.Combine(Root, "src", "Watchious.Hosts.WearOS");
        var methods = InterfaceMethod().Matches(File.ReadAllText(Path.Combine(host, "IWatchiousActivityExtension.cs")))
            .Select(match => match.Groups[1].Value).ToList();
        var activity = File.ReadAllText(Path.Combine(host, "WatchiousActivity.cs"));

        // Act
        var missing = methods.Where(method => !activity.Contains($"extension.{method}(this", StringComparison.Ordinal)).ToList();

        // Assert
        methods.Count.ShouldBe(5);
        missing.ShouldBeEmpty("WatchiousActivity never calls these methods of its extensions");
    }

    [Fact]
    public async Task GeneratedList_HasEveryExtensionOnceAndTheConstantsOfTheirCapabilities()
    {
        // Arrange
        const string items = """
            <WatchiousWatchOSHostSource Include="Plain.swift" />
            <WatchiousWatchOSHostSource Include="Push.swift;PushModel.swift" HostExtensionType="PushExtension" HostCapabilities="RemoteNotifications" />
            <WatchiousWatchOSHostSource Include="Links.swift" HostExtensionType="LinksExtension;HandoffExtension" />
            """;

        // Act
        var (exitCode, output, swift) = await GenerateAsync("extensions", items);

        // Assert
        exitCode.ShouldBe(0, output);
        swift.ShouldContain("let watchiousHostExtensions: [any WatchiousHostExtension] = [");
        SwiftObject().Matches(swift).Select(match => match.Groups[1].Value)
            .ShouldBe(["PushExtension", "LinksExtension", "HandoffExtension"]);
        output.ShouldContain("constants=[WATCHIOUS_REMOTE_NOTIFICATIONS]");
    }

    [Fact]
    public async Task GeneratedList_WithoutAnyExtension_IsEmpty()
    {
        // Act
        var (exitCode, output, swift) = await GenerateAsync("none", """<WatchiousWatchOSHostSource Include="Plain.swift" />""");

        // Assert
        exitCode.ShouldBe(0, output);
        swift.ShouldContain("let watchiousHostExtensions: [any WatchiousHostExtension] = [");
        SwiftObject().Matches(swift).ShouldBeEmpty();
        output.ShouldContain("constants=[]");
    }

    [Fact]
    public async Task UnknownCapability_FailsTheBuild()
    {
        // Act
        var (exitCode, output, _) = await GenerateAsync(
            "unknown",
            """<WatchiousWatchOSHostSource Include="Push.swift" HostExtensionType="PushExtension" HostCapabilities="RemoteNotification" />""");

        // Assert
        exitCode.ShouldNotBe(0);
        output.ShouldContain("WATCHIOUS008");
        output.ShouldContain("'RemoteNotification'");
    }

    private static async Task<(int ExitCode, string Output, string Swift)> GenerateAsync(string name, string items)
    {
        var folder = Directory.CreateDirectory(Path.Combine(AppContext.BaseDirectory, "HostExtensions", name)).FullName;
        var project = Path.Combine(folder, "App.proj");
        var targets = Path.Combine(Root, "src", "Watchious.Sdk", "build", "Watchious.Sdk.HostExtensions.targets");
        await File.WriteAllTextAsync(project, $"""
            <Project>
              <PropertyGroup><IntermediateOutputPath>obj/</IntermediateOutputPath></PropertyGroup>
              <ItemGroup>{items}</ItemGroup>
              <Import Project="{targets}" />
              <Target Name="Generate" DependsOnTargets="_WatchiousGenerateHostExtensions">
                <Message Importance="high" Text="constants=[$(_WatchiousHostConstants)]" />
              </Target>
            </Project>
            """);

        var start = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, WorkingDirectory = folder };
        foreach (var argument in (string[])["msbuild", project, "-nologo", "-t:Generate", "-nodeReuse:false"])
        {
            start.ArgumentList.Add(argument);
        }

        using var process = Process.Start(start)!;
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        var swift = Path.Combine(folder, "obj", "WatchiousHostExtensions.g.swift");
        return (process.ExitCode, output, File.Exists(swift) ? await File.ReadAllTextAsync(swift) : "");
    }

    [GeneratedRegex(@"^protocol .*?^}", RegexOptions.Multiline | RegexOptions.Singleline)]
    private static partial Regex SwiftProtocol();

    [GeneratedRegex(@"^    func (\w+)\(", RegexOptions.Multiline)]
    private static partial Regex SwiftFunction();

    [GeneratedRegex(@"^    void (\w+)\(", RegexOptions.Multiline)]
    private static partial Regex InterfaceMethod();

    [GeneratedRegex(@"^    (\w+)\(\),", RegexOptions.Multiline)]
    private static partial Regex SwiftObject();
}
