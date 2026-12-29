using System.Diagnostics;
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
    public async Task Run_ThatTakesLongerThanItsTimeout_ThrowsATimeoutException()
    {
        // Arrange
        var command = OperatingSystem.IsWindows() ? "ping -n 30 127.0.0.1 > nul" : "sleep 30";
        var elapsed = Stopwatch.StartNew();

        // Act
        await Should.ThrowAsync<TimeoutException>(
            () => RunShellAsync(command, TestContext.Current.CancellationToken, TimeSpan.FromMilliseconds(200)));

        // Assert
        elapsed.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(20));
    }

    [Fact]
    public async Task Run_ThatIsCancelled_EndsTheTool()
    {
        // Arrange
        var cancellationToken = TestContext.Current.CancellationToken;
        var file = new FileInfo(Path.Combine(Path.GetTempPath(), $"watchious-{Guid.NewGuid():N}"));
        // Writes a line every second, for a minute.
        var command = OperatingSystem.IsWindows()
            ? $"for /L %i in (1,1,60) do @(echo %i>> {file.FullName} & ping -n 2 127.0.0.1 > nul)"
            : $"for i in $(seq 60); do echo $i >> {file.FullName}; sleep 1; done";
        using var stopping = new CancellationTokenSource();
        var running = RunShellAsync(command, stopping.Token);
        while (!File.Exists(file.FullName))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(50), cancellationToken);
        }

        // Act
        await stopping.CancelAsync();
        await Should.ThrowAsync<OperationCanceledException>(() => running);

        // Assert
        await Task.Delay(TimeSpan.FromSeconds(1), cancellationToken);
        file.Refresh();
        var length = file.Length;
        await Task.Delay(TimeSpan.FromSeconds(3), cancellationToken);
        file.Refresh();
        file.Length.ShouldBe(length);
    }

    private static Task<string> RunShellAsync(string command, CancellationToken cancellationToken, TimeSpan? timeout = null)
    {
        return OperatingSystem.IsWindows()
            ? Tool.RunAsync("cmd.exe", ["/c", command], cancellationToken, timeout)
            : Tool.RunAsync("/bin/sh", ["-c", command], cancellationToken, timeout);
    }
}
