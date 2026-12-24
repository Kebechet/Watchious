using System.Text.RegularExpressions;
using System.Xml.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// Each error and warning of a build has a code, and a link to its part of docs/troubleshooting.md, where its cause and its
// fix are.
public partial class DiagnosticHelpTests
{
    private const string Page = "https://github.com/Kebechet/Watchious/blob/main/docs/troubleshooting.md#";

    private static readonly string Root = HostCoverageTests.FindRepositoryRoot();
    private static readonly string[] Headings = File.ReadAllLines(Path.Combine(Root, "docs", "troubleshooting.md"));

    [Fact]
    public void EveryErrorAndWarningOfTheSdk_HasACodeAndItsLink()
    {
        // Arrange
        var tasks = Directory.GetFiles(Path.Combine(Root, "src", "Watchious.Sdk", "build"), "*.targets")
            .SelectMany(file => XDocument.Load(file).Descendants(), (_, element) => element)
            .Where(element => element.Name.LocalName is "Error" or "Warning")
            .ToList();

        // Assert
        tasks.ShouldNotBeEmpty();
        foreach (var task in tasks)
        {
            var code = task.Attribute("Code")?.Value;
            code.ShouldNotBeNull(task.ToString());
            task.Attribute("HelpLink")?.Value.ShouldBe("$(_WatchiousHelpLink)" + code["WATCHIOUS".Length..], task.ToString());
        }
    }

    [Fact]
    public void EveryDiagnosticOfTheCompiler_HasItsLink()
    {
        // Arrange
        var analyzers = typeof(RoutesGenerator).Assembly.GetTypes()
            .Where(type => type.IsSubclassOf(typeof(DiagnosticAnalyzer)))
            .SelectMany(type => ((DiagnosticAnalyzer)Activator.CreateInstance(type)!).SupportedDiagnostics);
        var generator = typeof(RoutesGenerator)
            .GetFields(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)
            .Select(field => field.GetValue(null))
            .OfType<DiagnosticDescriptor>();

        // Act
        var diagnostics = analyzers.Concat(generator).ToList();

        // Assert
        diagnostics.Count.ShouldBeGreaterThan(5);
        foreach (var diagnostic in diagnostics)
        {
            diagnostic.HelpLinkUri.ShouldBe(Page + diagnostic.Id.ToLowerInvariant());
        }
    }

    [Fact]
    public void EveryCode_IsOnThePage()
    {
        // Arrange
        string[] extensions = [".targets", ".cs", ".py", ".sh"];
        var codes = new[] { "Watchious.Sdk", "Watchious.SourceGenerators", "Watchious.AppIcon" }
            .SelectMany(project => Directory.GetFiles(Path.Combine(Root, "src", project), "*", SearchOption.AllDirectories))
            .Where(file => extensions.Contains(Path.GetExtension(file)))
            .SelectMany(file => Code().Matches(File.ReadAllText(file)), (_, match) => match.Value)
            .Distinct();

        // Act
        var missing = codes.Except(Headings.Where(line => line.StartsWith("### ", StringComparison.Ordinal)).Select(line => line[4..]));

        // Assert
        missing.ShouldBeEmpty();
    }

    [GeneratedRegex(@"WATCHIOUS\d{3}")]
    private static partial Regex Code();
}
