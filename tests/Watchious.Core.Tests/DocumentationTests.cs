using System.Text.RegularExpressions;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

public partial class DocumentationTests
{
    private const string OwnReadme = "https://github.com/Kebechet/Watchious#";
    private const string OwnFiles = "https://github.com/Kebechet/Watchious/blob/main/";

    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();

    public static TheoryData<string> Documents =>
    [
        .. new[] { "docs", "demo", "src" }
            .SelectMany(folder => Directory.GetFiles(Path.Combine(Root, folder), "*.md", SearchOption.AllDirectories))
            .Concat([Path.Combine(Root, "README.md"), Path.Combine(Root, "CHANGELOG.md")])
            .Select(file => Path.GetRelativePath(Root, file).Replace('\\', '/'))
            .Where(file => !file.Contains("/bin/") && !file.Contains("/obj/")),
    ];

    [Theory]
    [MemberData(nameof(Documents))]
    public void Links_InTheRepository_LeadSomewhere(string document)
    {
        // Arrange
        var text = CodeBlock().Replace(File.ReadAllText(Path.Combine(Root, document)), "");

        // Act
        var broken = MarkdownLink().Matches(text).Select(match => match.Groups["target"].Value)
            .Where(target => !LeadsSomewhere(document, target))
            .Distinct();

        // Assert
        broken.ShouldBeEmpty();
    }

    // The README's table is what a user goes by. The versions themselves are set in these files.
    [Theory]
    [InlineData("src/Watchious.Sdk/build/Watchious.Sdk.props", "<_WatchiousTestedIOSSdkVersions>(.+)</")]
    [InlineData("src/Watchious.Sdk/build/Watchious.Sdk.watchOS.targets", "<_WatchiousTestedDotNetSdkVersion[^>]*>(.+)</")]
    [InlineData("src/Watchious.Sdk/build/Watchious.Sdk.BeforeCommon.targets", @"<SupportedOSPlatformVersion [^>]*>(\d+)</")]
    [InlineData("src/Watchious.Hosts.WearOS/Watchious.Hosts.WearOS.csproj", "compose-material3\" Version=\"([^\"]+)\"")]
    [InlineData(".github/workflows/packages.yml", "(?:XCODE_VERSION|DOTNET_SDK_VERSION|DOTNET_WORKLOAD_SET): '(.+)'")]
    public void SupportedVersions_AreInTheReadme(string file, string pattern)
    {
        // Arrange
        var section = Regex.Match(File.ReadAllText(Path.Combine(Root, "README.md")), "\n## Supported versions\r?\n(.*?)\n## ", RegexOptions.Singleline).Value;

        // Act
        var versions = Regex.Matches(File.ReadAllText(Path.Combine(Root, file)), pattern)
            .SelectMany(match => match.Groups[1].Value.Split(';'))
            .Distinct()
            .ToList();

        // Assert
        versions.ShouldNotBeEmpty();
        versions.Where(version => !Regex.IsMatch(section, $@"(?<![\d.]){Regex.Escape(version)}(?![\d]|\.\d)")).ShouldBeEmpty();
    }

    private static bool LeadsSomewhere(string document, string target)
    {
        if (target.StartsWith(OwnReadme, StringComparison.Ordinal))
        {
            target = "/README.md#" + target[OwnReadme.Length..];
        }
        else if (target.StartsWith(OwnFiles, StringComparison.Ordinal))
        {
            target = "/" + target[OwnFiles.Length..];
        }
        else if (target.Contains(':'))
        {
            return true;
        }

        var parts = target.Split('#');
        var file = parts[0] switch
        {
            "" => Path.Combine(Root, document),
            ['/', .. var path] => Path.Combine(Root, path),
            _ => Path.Combine(Root, Path.GetDirectoryName(document)!, parts[0]),
        };
        if (parts.Length == 1 || !File.Exists(file))
        {
            return parts.Length == 1 && Path.Exists(file);
        }

        return AnchorsOf(file).Contains(parts[1]);
    }

    // As GitHub makes them of the headings.
    private static HashSet<string> AnchorsOf(string file)
    {
        var text = CodeBlock().Replace(File.ReadAllText(file), "");
        var anchors = Id().Matches(text).Select(match => match.Groups["id"].Value).Append("readme").ToHashSet();
        foreach (Match heading in Heading().Matches(text))
        {
            var name = NotInAnchor().Replace(Tag().Replace(heading.Groups["text"].Value, "").Trim().ToLowerInvariant(), "").Replace(' ', '-');
            var number = 0;
            while (!anchors.Add(number == 0 ? name : $"{name}-{number}"))
            {
                number++;
            }
        }

        return anchors;
    }

    [GeneratedRegex(@"^ *```.*?^ *```", RegexOptions.Singleline | RegexOptions.Multiline)]
    private static partial Regex CodeBlock();

    [GeneratedRegex(@"\]\((?<target>[^)\s]+)\)")]
    private static partial Regex MarkdownLink();

    [GeneratedRegex(@"^#+ (?<text>.+?)\r?$", RegexOptions.Multiline)]
    private static partial Regex Heading();

    [GeneratedRegex("<a id=\"(?<id>[^\"]+)\"")]
    private static partial Regex Id();

    [GeneratedRegex("<[^>]+>")]
    private static partial Regex Tag();

    [GeneratedRegex(@"[^\p{L}\p{N}\- _]")]
    private static partial Regex NotInAnchor();
}
