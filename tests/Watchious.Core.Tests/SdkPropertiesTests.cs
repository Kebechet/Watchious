using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// The properties that the SDK sets for an app that doesn't set them itself (Watchious.Sdk.BeforeCommon.targets).
public sealed class SdkPropertiesTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-properties").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("net10.0-android", "", "2G")]
    [InlineData("net10.0-android", "<JavaMaximumHeapSize>3G</JavaMaximumHeapSize>", "3G")]
    [InlineData("net10.0", "", "")]
    public async Task JavaMemory_IsEnoughForCompose_UnlessTheAppSaysOtherwise(string framework, string own, string expected)
    {
        // Arrange
        var project = Path.Combine(_folder, "App.proj");
        var targets = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src/Watchious.Sdk/build/Watchious.Sdk.BeforeCommon.targets");
        await File.WriteAllTextAsync(project, $"""
            <Project>
              <PropertyGroup>
                <TargetFramework>{framework}</TargetFramework>
                {own}
              </PropertyGroup>
              <Import Project="{targets}" />
              <Target Name="Show">
                <Message Importance="High" Text="memory [$(JavaMaximumHeapSize)]" />
              </Target>
            </Project>
            """, TestContext.Current.CancellationToken);

        // Act
        var (exitCode, output) = await MSBuildRun.StartAsync(project, "Show");

        // Assert
        exitCode.ShouldBe(0, output);
        output.ShouldContain($"memory [{expected}]");
    }
}
