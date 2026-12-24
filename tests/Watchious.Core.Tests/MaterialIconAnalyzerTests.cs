using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.Controls;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warning for a MaterialIcon that the build can't read from the page, so that a Release build would drop the icon.
public class MaterialIconAnalyzerTests
{
    [Theory]
    [InlineData("""<Image MaterialIcon="@icon" />""")]
    [InlineData("""<Image MaterialIcon=@icon />""")]
    [InlineData("""<Image MaterialIcon='@(isOutside ? "Hiking" : "Pool")' />""")]
    [InlineData("""<ExerciseRow MaterialIcon = "@exercise.Icon" />""")]
    public async Task ExpressionAsTheName_Warns(string markup)
    {
        // Act
        var diagnostics = await AnalyzeAsync("@page \"/icons\"\n\n" + markup);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS016");
        diagnostic.Location.GetLineSpan().Path.ShouldBe("Icons.razor");
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(2);
    }

    [Theory]
    [InlineData("""<Image MaterialIcon="Hiking" />""")]
    [InlineData("""<Image MaterialIcon='Hiking' Description="@name" />""")]
    [InlineData("""<Image Icon="@icon" />""")]
    [InlineData("""@* <Image MaterialIcon="@icon" /> *@""")]
    [InlineData("""<!-- <Image MaterialIcon="@icon" /> -->""")]
    [InlineData("""@code { Image Hike() => new() { MaterialIcon = @"Hiking" }; }""")]
    public async Task NameInThePage_IsFine(string markup)
    {
        // Act
        var diagnostics = await AnalyzeAsync(markup);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    // The app has listed what its icons can be, and Apple Watch has no Material icons.
    [Theory]
    [InlineData("WatchiousListsMaterialIcons", "true")]
    [InlineData("WatchiousTargetPlatform", "watchos")]
    public async Task ExpressionThatNeedsNoList_IsFine(string property, string value)
    {
        // Act
        var diagnostics = await AnalyzeAsync("""<Image MaterialIcon="@icon" />""", new() { [property] = value });

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string page, Dictionary<string, string>? properties = null)
    {
        var references = new[] { typeof(object).Assembly, typeof(Image).Assembly };
        var compilation = CSharpCompilation.Create(
            "App",
            [],
            references.Select(assembly => MetadataReference.CreateFromFile(assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var options = new AnalyzerOptions([new RazorText("Icons.razor", page)], new BuildProperties(properties ?? []));
        return compilation
            .WithAnalyzers([new MaterialIconAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
