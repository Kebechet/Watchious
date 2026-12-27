using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.Controls;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warnings for a MaterialIcon that the build can't read from the page, so that a Release build would drop the icon, and for one that
// Compose doesn't have.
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
    [InlineData("WatchiousMaterialIconNames", "Hiking|Pool")]
    [InlineData("WatchiousTargetPlatform", "watchos")]
    public async Task ExpressionThatNeedsNoList_IsFine(string property, string value)
    {
        // Act
        var diagnostics = await AnalyzeAsync("""<Image MaterialIcon="@icon" />""", new() { [property] = value });

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("""<Image MaterialIcon="Foggy" />""", "'Foggy', so a Wear OS watch doesn't show it: it can be one of Google's newer Material Symbols")]
    [InlineData("""<Image MaterialIcon='directions_boat' />""", "it is called 'DirectionsBoat' there")]
    [InlineData("""<Image MaterialIcon="3d_rotation" />""", "it is called '_3dRotation' there")]
    [InlineData("""@code { Image Hike() => new() { MaterialIcon = @"hiking" }; }""", "it is called 'Hiking' there")]
    public async Task NameThatComposeDoesNotHave_Warns(string markup, string message)
    {
        // Act
        var diagnostics = await AnalyzeAsync("@page \"/icons\"\n\n" + markup, new() { ["WatchiousMaterialIconNames"] = "Hiking" });

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS039");
        diagnostic.GetMessage().ShouldContain(message);
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(2);
    }

    [Theory]
    [InlineData("new Image { MaterialIcon = name }", "WATCHIOUS016")]
    [InlineData("new Image { MaterialIcon = name.Length > 3 ? \"Hiking\" : \"Pool\" }", "WATCHIOUS016")]
    [InlineData("new Image { MaterialIcon = \"Foggy\" }", "WATCHIOUS039")]
    [InlineData("new Image { MaterialIcon = \"Hiking\" }", null)]
    [InlineData("new Image { MaterialIcon = @\"Hiking\" }", null)]
    [InlineData("new Image { MaterialIcon = null }", null)]
    [InlineData("new Own { MaterialIcon = name }", null)]
    public async Task NameInCode_IsCheckedToo(string creation, string? id)
    {
        // Arrange
        var code = $$"""
            using Watchious.Controls;
            class Own { public string MaterialIcon { get; set; } }
            class Icons { object Create(string name) => {{creation}}; }
            """;

        // Act
        var diagnostics = await AnalyzeAsync("", code: code);

        // Assert
        diagnostics.Select(diagnostic => diagnostic.Id).ShouldBe(id is null ? [] : [id]);
    }

    [Fact]
    public async Task ListedNameThatComposeDoesNotHave_Warns()
    {
        // Act
        var diagnostics = await AnalyzeAsync("""<Image MaterialIcon="@icon" />""", new() { ["WatchiousMaterialIconNames"] = "Hiking|Foggy|_3dRotation" });

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS039");
        diagnostic.GetMessage().ShouldContain("'Foggy'");
    }

    [Fact]
    public async Task NameOfAnAppleWatchApp_IsNotLookedUp()
    {
        // Act
        var diagnostics = await AnalyzeAsync("""<Image MaterialIcon="Foggy" />""", new()
        {
            ["WatchiousTargetPlatform"] = "watchos",
            ["WatchiousMaterialIconNames"] = "Foggy",
        });

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string page, Dictionary<string, string>? properties = null, string code = "")
    {
        var references = new[] { typeof(object).Assembly, typeof(Image).Assembly };
        var compilation = CSharpCompilation.Create(
            "App",
            [CSharpSyntaxTree.ParseText(code)],
            references.Select(assembly => MetadataReference.CreateFromFile(assembly.Location)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        var options = new AnalyzerOptions([new RazorText("Icons.razor", page)], new BuildProperties(properties ?? []));
        return compilation
            .WithAnalyzers([new MaterialIconAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
