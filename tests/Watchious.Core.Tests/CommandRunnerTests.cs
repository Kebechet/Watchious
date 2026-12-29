using System.IO.Pipes;
using Shouldly;
using Watchious.Doctor;
using Xunit;

namespace Watchious.Core.Tests;

// Not in parallel with other tests: a program that one of them starts would get the pipe too, and hold on to it.
[CollectionDefinition(nameof(CommandRunnerTests), DisableParallelization = true)]
[Collection(nameof(CommandRunnerTests))]
public sealed class CommandRunnerTests
{
    [Fact]
    public async Task ProgramThatIsLeftRunning_DoesNotHoldOnToOutput()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows gives a child process handles that it isn't told about.");

        // Arrange
        using var output = new AnonymousPipeServerStream(PipeDirection.In, HandleInheritability.Inheritable);
        var server = new Command("cmd.exe", ["/c", "start /b ping -n 8 127.0.0.1"], LeavesServerRunning: true);

        // Act
        var result = await new CommandRunner().RunAsync(server, TimeSpan.FromSeconds(20));

        // Assert
        result.IsSuccess.ShouldBeTrue();
        output.DisposeLocalCopyOfClientHandle();
        using var beforePingEnds = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        beforePingEnds.CancelAfter(TimeSpan.FromSeconds(4));
        (await output.ReadAsync(new byte[1], beforePingEnds.Token)).ShouldBe(0);
    }
}
