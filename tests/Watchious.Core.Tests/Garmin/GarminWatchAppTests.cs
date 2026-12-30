using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Shouldly;
using Watchious.Garmin;
using Xunit;

namespace Watchious.Core.Tests.Garmin;

// CI has no Garmin SDK to build the watch's app with, so this checks that it speaks of the same things as the C# side.
public partial class GarminWatchAppTests
{
    private static readonly string Folder = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "platforms", "Garmin");

    private static readonly string Source = string.Concat(Directory.GetFiles(Path.Combine(Folder, "source"), "*.mc").Select(File.ReadAllText));

    [Fact]
    public void WatchApp_AsksTheServersAddress()
    {
        Source.ShouldContain($"\"http://127.0.0.1:{GarminServer.DefaultPort}{GarminServer.Path}/\"");
        XDocument.Load(Path.Combine(Folder, "manifest.xml")).Descendants().Attributes("id").Select(id => id.Value).ShouldContain("Communications");
    }

    [Fact]
    public void WatchApp_ReadsEveryNameThatTheServerSends()
    {
        // Arrange
        var screen = new GarminScreen("1", "Title", true, [new GarminRow("Text", "Detail", "2", true)], new Dictionary<string, GarminAction>());
        using var json = JsonDocument.Parse(screen.ToJson(1));
        var names = json.RootElement.EnumerateObject().Concat(json.RootElement.GetProperty("rows")[0].EnumerateObject()).Select(property => property.Name)
            .Append("code").ToList();

        // Act
        var missing = names.Where(name => !Source.Contains($"[\"{name}\"]"));

        // Assert
        names.ShouldBe(["version", "key", "title", "back", "rows", "text", "detail", "id", "on", "code"], ignoreOrder: true);
        missing.ShouldBeEmpty();
        Source.ShouldContain($"select(\"{GarminScreenBuilder.BackId}\")");
    }

    [Fact]
    public void WatchApp_HasEveryTextThatItShows()
    {
        // Act
        var used = StringResource().Matches(Source).Select(match => match.Groups[1].Value).Append("AppName").Distinct();
        var defined = XDocument.Load(Path.Combine(Folder, "resources", "strings", "strings.xml")).Descendants("string").Select(text => text.Attribute("id")!.Value);

        // Assert
        defined.ShouldBe(used, ignoreOrder: true);
    }

    [GeneratedRegex(@"Rez\.Strings\.(\w+)")]
    private static partial Regex StringResource();
}
