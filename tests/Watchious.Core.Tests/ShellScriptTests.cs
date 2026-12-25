using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public partial class ShellScriptTests
{
    // grep -q stops reading at its first match. A command that still writes to it then fails, and with pipefail so does the pipe,
    // although grep found the text (https://github.com/Kebechet/Watchious/issues/258). Use grep -q … <<< "$text", or for the output
    // of a command grep … > /dev/null.
    [Fact]
    public void ScriptsWithPipefail_DontPipeIntoGrepQ()
    {
        // Arrange
        var root = HostCoverageTests.FindRepositoryRoot();
        var scripts = new[] { Path.Combine(root, ".github", "scripts"), Path.Combine(root, "src", "Watchious.Sdk", "tools") }
            .SelectMany(folder => Directory.GetFiles(folder, "*.sh"))
            .Where(file => File.ReadAllText(file).Contains("pipefail"))
            .ToList();

        // Act
        var pipes = scripts.SelectMany(file => File.ReadLines(file)
            .Select((line, index) => (Text: $"{Path.GetFileName(file)}:{index + 1}: {line.Trim()}", Line: line))
            .Where(line => PipeIntoQuietGrep().IsMatch(line.Line))
            .Select(line => line.Text));

        // Assert
        scripts.ShouldNotBeEmpty();
        pipes.ShouldBeEmpty();
    }

    [GeneratedRegex(@"\|\s*grep\s+(-\S+\s+)*-[a-zA-Z]*q")]
    private static partial Regex PipeIntoQuietGrep();
}
