using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.Controls;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warning for a Toggle that a screen reader has no name for.
public class ToggleNameAnalyzerTests
{
    [Theory]
    [InlineData("""<Toggle @bind-IsOn="isOn" />""")]
    [InlineData("""<Toggle IsOn="isOn" IsOnChanged="@(isOn => Text = "on")" />""")]
    [InlineData("""<Toggle IsOn="@(count > 3)" AutomationId="Text" />""")]
    [InlineData("<Toggle\n    @bind-IsOn=\"isOn\"\n    BackgroundColor=\"Colors.Red\"></Toggle>")]
    public async Task ToggleWithoutAName_Warns(string markup)
    {
        // Act
        var diagnostics = await AnalyzeAsync("@page \"/settings\"\n\n" + markup);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS028");
        diagnostic.Location.GetLineSpan().Path.ShouldBe("Settings.razor");
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(2);
    }

    [Theory]
    [InlineData("""<Toggle Text="Sound" @bind-IsOn="isOn" />""")]
    [InlineData("""<Toggle IsOn="@(count > 3)" Text="@(isOn ? "On" : "Off")" />""")]
    [InlineData("""<Toggle @bind-IsOn="isOn" Description="Sound" />""")]
    [InlineData("""<Toggle @bind-IsOn="isOn" IsAccessibilityHidden="true" />""")]
    [InlineData("""<ToggleRow @bind-IsOn="isOn" />""")]
    [InlineData("""@* <Toggle @bind-IsOn="isOn" /> *@""")]
    [InlineData("""@code { private List<Toggle> toggles = []; }""")]
    public async Task ToggleWithAName_IsFine(string markup)
    {
        // Act
        var diagnostics = await AnalyzeAsync(markup);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string page)
    {
        var references = new[] { typeof(object).Assembly, typeof(Toggle).Assembly };
        var compilation = CSharpCompilation.Create(
            "App",
            [],
            references.Select(assembly => MetadataReference.CreateFromFile(assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var options = new AnalyzerOptions([new RazorText("Settings.razor", page)], new BuildProperties([]));
        return compilation
            .WithAnalyzers([new ToggleNameAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
