using System.Collections.Immutable;
using Microsoft.AspNetCore.Components;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using Watchious.Navigation;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The route generator's diagnostics, for pages declared with [Route], the attribute an @page directive becomes.
public class RoutesGeneratorTests
{
    [Fact]
    public void SameRoutes_AreAnError()
    {
        // Act
        var diagnostics = Generate("""
            [Route("/items/{Id:int}")] public class ItemPage : ComponentBase { }
            [Route("/Items/{Number:int}")] public class NumberPage : ComponentBase { }
            """);

        // Assert
        diagnostics.Select(diagnostic => diagnostic.Id).ShouldBe(["WATCHIOUS004"]);
        diagnostics[0].Severity.ShouldBe(DiagnosticSeverity.Error);
    }

    [Fact]
    public void RoutesWithOverlappingNumbers_AreAWarning()
    {
        // Act
        var diagnostics = Generate("""
            [Route("/items/{Id:int}")] public class ItemPage : ComponentBase { }
            [Route("/items/{Id:long}")] public class LongItemPage : ComponentBase { }
            """);

        // Assert
        diagnostics.Select(diagnostic => diagnostic.Id).ShouldBe(["WATCHIOUS005"]);
        diagnostics[0].Severity.ShouldBe(DiagnosticSeverity.Warning);
    }

    [Fact]
    public void RoutesThatPrecedenceTellsApart_AreFine()
    {
        // Act
        var diagnostics = Generate("""
            [Route("/items")] public class ItemsPage : ComponentBase { }
            [Route("/items/new")] public class NewItemPage : ComponentBase { }
            [Route("/items/{Id:int}")] public class ItemPage : ComponentBase { }
            [Route("/items/{Name}")] public class NamedItemPage : ComponentBase { }
            [Route("/items/{Id:guid}")] public class GuidItemPage : ComponentBase { }
            """);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    // From .NET 11 the Razor generator's declaration of each page, with its [Route], is in the compilation that other
    // generators see, so the generator finds a .razor page also as a class.
    [Fact]
    public void RazorPageAlsoDeclaredAsAClass_CountsOnce()
    {
        // Act
        var diagnostics = Generate(
            """[Route("/apis")] public partial class ApisPage : ComponentBase { }""",
            new RazorText("ApisPage.razor", "@page \"/apis\"\n<Label>APIs</Label>\n"));

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public void RazorPageWithARouteInItsCodeBehind_GetsBothRoutes()
    {
        // Act
        var (diagnostics, generated) = GenerateWithSource(
            """[Route("/b/{Id:int}")] public partial class TwoRoutesPage : ComponentBase { }""",
            new RazorText("TwoRoutesPage.razor", "@page \"/a\"\n<Label>Two</Label>\n"));

        // Assert
        diagnostics.ShouldBeEmpty();
        generated.ShouldContain("builder.AddRoute<global::App.TwoRoutesPage>(\"/a\");");
        generated.ShouldContain("builder.AddRoute<global::App.TwoRoutesPage>(\"/b/{Id:int}\");");
    }

    // Not the program's entry point, although its helper has that name.
    [Theory]
    [InlineData("MainPage", "Main")]
    // A method can't have the name of its class.
    [InlineData("RoutesPage", "RoutesPage")]
    [InlineData("Routes", "RoutesPage")]
    [InlineData("SummaryPage", "Summary")]
    [InlineData("Page", "Page")]
    public void Helper_CompilesWithoutAWarning(string page, string helper)
    {
        // Arrange
        var compilation = Compile($$"""
            public static class Pages { [Route("/here")] public class {{page}} : ComponentBase { } }
            public static class Program { public static void Main() { } }
            """, OutputKind.ConsoleApplication);

        // Act
        CreateDriver().RunGeneratorsAndUpdateCompilation(compilation, out var withRoutes, out _, TestContext.Current.CancellationToken);

        // Assert
        withRoutes.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)
            .Select(diagnostic => diagnostic.ToString())
            .ShouldBeEmpty();
        withRoutes.GetTypeByMetadataName("App.Routes")!.GetMembers(helper).ShouldHaveSingleItem();
    }

    private static ImmutableArray<Diagnostic> Generate(string pages, params AdditionalText[] razorFiles)
    {
        return GenerateWithSource(pages, razorFiles).Diagnostics;
    }

    private static (ImmutableArray<Diagnostic> Diagnostics, string Generated) GenerateWithSource(string pages, params AdditionalText[] razorFiles)
    {
        var compilation = Compile(pages, OutputKind.DynamicallyLinkedLibrary);
        var result = CreateDriver(razorFiles).RunGenerators(compilation).GetRunResult();
        return (result.Diagnostics, string.Join("\n", result.GeneratedTrees.Select(tree => tree.ToString())));
    }

    private static CSharpCompilation Compile(string pages, OutputKind outputKind)
    {
        var source = "using Microsoft.AspNetCore.Components;\nnamespace App;\n" + pages;
        var references = AppDomain.CurrentDomain.GetAssemblies()
            .Append(typeof(RouteAttribute).Assembly)
            .Append(typeof(IWatchiousRoutes).Assembly)
            .Where(assembly => !assembly.IsDynamic && assembly.Location.Length > 0)
            .Distinct()
            .Select(assembly => MetadataReference.CreateFromFile(assembly.Location));
        return CSharpCompilation.Create("App", [CSharpSyntaxTree.ParseText(source)], references, new CSharpCompilationOptions(outputKind));
    }

    private static GeneratorDriver CreateDriver(params AdditionalText[] razorFiles)
    {
        return CSharpGeneratorDriver.Create(
            [new RoutesGenerator().AsSourceGenerator()],
            razorFiles,
            optionsProvider: new BuildProperties(new() { ["RootNamespace"] = "App" }));
    }
}
