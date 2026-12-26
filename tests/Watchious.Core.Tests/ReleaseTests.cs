using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// What a release changes besides its version (README, "Publishing"). CHANGELOG.md says where the repository is: with "Unreleased" the version
// in Directory.Build.props is on nuget.org, and without it that version is the next one to be published.
public partial class ReleaseTests
{
    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();
    private static readonly string Version = Property("Directory.Build.props", "Version")!;
    private static readonly string NewestRelease = Property("Directory.Build.targets", "WatchiousNewestRelease")!;
    private static readonly bool IsVersionReleased = Regex.IsMatch(File.ReadAllText(Path.Combine(Root, "CHANGELOG.md")), "^## Unreleased", RegexOptions.Multiline);

    [Fact]
    public void PublicApi_IsComparedWithTheNewestRelease()
    {
        if (IsVersionReleased)
        {
            NewestRelease.ShouldBe(
                Version,
                $"{Version} is released: write it into WatchiousNewestRelease in Directory.Build.targets, and delete each src/*/CompatibilitySuppressions.xml.");
        }
        else
        {
            NewestRelease.ShouldNotBe(Version, "There is nothing to compare the next version with before it is released.");
        }
    }

    [Fact]
    public void PackageThatIsNew_SaysSoOnlyUntilItsFirstRelease()
    {
        // Act
        var releases = Directory.GetFiles(Path.Combine(Root, "src"), "*.csproj", SearchOption.AllDirectories)
            .Select(project => (Project: Path.GetFileName(project), Release: Property(project, "WatchiousNotInRelease")))
            .Where(package => package.Release is not null)
            .ToList();

        // Assert
        foreach (var (project, release) in releases)
        {
            release.ShouldBe(NewestRelease, $"{project}: remove WatchiousNotInRelease, as {NewestRelease} has the package.");
        }
    }

    [Fact]
    public void RulesOfTheAnalyzers_AreShippedWithTheVersion()
    {
        // Arrange
        var folder = Path.Combine(Root, "src", "Watchious.SourceGenerators");
        var shipped = File.ReadAllText(Path.Combine(folder, "AnalyzerReleases.Shipped.md"));
        var unshipped = File.ReadAllText(Path.Combine(folder, "AnalyzerReleases.Unshipped.md"));

        // Assert
        Rule().IsMatch(shipped).ShouldBeTrue();
        if (!IsVersionReleased)
        {
            Rule().IsMatch(unshipped).ShouldBeFalse($"Move the rules of AnalyzerReleases.Unshipped.md to '## Release {Version.Split('-')[0]}' in AnalyzerReleases.Shipped.md.");
        }
    }

    [GeneratedRegex("^WATCHIOUS[0-9]{3} ", RegexOptions.Multiline)]
    private static partial Regex Rule();

    private static string? Property(string file, string name) =>
        XDocument.Load(Path.Combine(Root, file)).Descendants(name).SingleOrDefault()?.Value;
}
