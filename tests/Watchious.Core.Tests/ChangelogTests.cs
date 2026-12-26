using System.Diagnostics;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// .github/scripts/changelog.py, whose output is the text of the version's GitHub release.
public class ChangelogTests
{
    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();

    [Fact]
    public async Task Section_IsThatOfTheVersionAlone_WithOneLineForEachParagraph()
    {
        // Arrange
        var changelog = Path.Combine(Path.GetTempPath(), $"watchious-changelog-{Guid.NewGuid():N}.md");
        await File.WriteAllTextAsync(
            changelog,
            """
            # Changelog

            ## Unreleased

            Not yet.

            ## 0.4.0-preview.1 (2027-01-05)

            **To update:** change
            the version ([more](https://example.com/a), [steps](README.md#updating)).

            - One with
              two lines
            - Another

            | Was | Now |
            |---|---|
            | `A` | `B` |

            ```diff
            -old
            +new
            ```

            ## 0.4.0

            Earlier.
            """,
            TestContext.Current.CancellationToken);

        // Act
        var (exitCode, output, _) = await RunAsync("0.4.0-preview.1", changelog);

        // Assert
        exitCode.ShouldBe(0);
        output.ReplaceLineEndings("\n").Trim().ShouldBe(
            """
            **To update:** change the version ([more](https://example.com/a), [steps](https://github.com/Kebechet/Watchious/blob/v0.4.0-preview.1/README.md#updating)).

            - One with two lines
            - Another

            | Was | Now |
            |---|---|
            | `A` | `B` |

            ```diff
            -old
            +new
            ```
            """.ReplaceLineEndings("\n"));
    }

    [Fact]
    public async Task VersionWithoutSection_StopsThePublishing()
    {
        // Act
        var (exitCode, _, error) = await RunAsync("9.9.9", Path.Combine(Root, "CHANGELOG.md"));

        // Assert
        exitCode.ShouldBe(1);
        error.ShouldContain("::error::CHANGELOG.md has no section '## 9.9.9'.");
    }

    [Fact]
    public void EachVersion_StartsWithHowToUpdate()
    {
        // Act
        var sections = File.ReadAllText(Path.Combine(Root, "CHANGELOG.md")).ReplaceLineEndings("\n").Split("\n## ").Skip(1).ToList();

        // Assert
        sections.ShouldNotBeEmpty();
        sections.ShouldAllBe(section => section.Split("\n\n", 2)[1].StartsWith("**To update:**"));
    }

    private static async Task<(int ExitCode, string Output, string Error)> RunAsync(string version, string changelog)
    {
        var start = new ProcessStartInfo(
            OperatingSystem.IsWindows() ? "python" : "python3",
            [Path.Combine(Root, ".github", "scripts", "changelog.py"), version, changelog])
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
        };
        using var process = Process.Start(start)!;
        var output = process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        return (process.ExitCode, await output, error);
    }
}
