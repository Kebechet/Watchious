using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// The device tests compare the rules with the files that Watchious writes on a watch.
public class BackupRulesTests
{
    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();

    [Fact]
    public void Readme_NamesTheFilesForAnAppWithItsOwnRules()
    {
        // Arrange
        var rules = Path.Combine(Root, "platforms", "WearOS", "host", "src", "main", "res", "xml", "watchious_backup_rules.xml");

        // Act
        var inReadme = ReadExcluded(Path.Combine(Root, "README.md"));

        // Assert
        inReadme.ShouldNotBeEmpty();
        inReadme.ShouldBe(ReadExcluded(rules));
    }

    private static string[] ReadExcluded(string path)
    {
        return [.. Regex.Matches(File.ReadAllText(path), "<exclude domain=\"[^\"]+\" path=\"[^\"]+\" />").Select(match => match.Value)];
    }
}
