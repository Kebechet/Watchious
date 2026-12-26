using Shouldly;
using Watchious.Testing;
using Xunit;

namespace Watchious.Core.Tests;

public class TestingToolTests
{
    [Fact]
    public async Task Run_ThatFails_ThrowsWithTheToolsError()
    {
        // Act
        var exception = await Should.ThrowAsync<InvalidOperationException>(() => RunShellAsync("echo no such device 1>&2 && exit 3", CancellationToken.None));

        // Assert
        exception.Message.ShouldEndWith("failed: no such device");
    }

    [Fact]
    public async Task Run_ThatIsCancelled_EndsTheTool()
    {
        // Arrange
        var file = Path.Combine(Path.GetTempPath(), $"watchious-{Guid.NewGuid():N}");
        var wait = OperatingSystem.IsWindows() ? "ping -n 3 127.0.0.1 > nul" : "sleep 2";
        using var stopping = new CancellationTokenSource(TimeSpan.FromMilliseconds(300));

        // Act
        await Should.ThrowAsync<OperationCanceledException>(() => RunShellAsync($"{wait} && echo ended > {file}", stopping.Token));
        await Task.Delay(TimeSpan.FromSeconds(3), TestContext.Current.CancellationToken);

        // Assert
        File.Exists(file).ShouldBeFalse();
    }

    private static Task<string> RunShellAsync(string command, CancellationToken cancellationToken)
    {
        return OperatingSystem.IsWindows()
            ? Tool.RunAsync("cmd.exe", ["/c", command], cancellationToken)
            : Tool.RunAsync("/bin/sh", ["-c", command], cancellationToken);
    }
}
