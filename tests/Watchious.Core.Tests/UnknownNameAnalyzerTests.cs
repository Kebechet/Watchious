using System.Collections.Immutable;
using Microsoft.AspNetCore.Components;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.Controls;
using Watchious.SourceGenerators;
using Xunit;
using Image = Watchious.Controls.Image;

namespace Watchious.Core.Tests;

// The error for controls and parameters that don't exist. The code is what the Razor compiler makes of the markup, which
// package-smoke.sh runs for real.
public class UnknownNameAnalyzerTests
{
    private const string Page = "/app/MainPage.razor";

    [Theory]
    [InlineData("""<Image Source="logo" Width="40" />""", "Image", "Width", "Width", "Image has no parameter 'Width'. Did you mean 'WidthRequest'?")]
    [InlineData("""<Button Text="Width" Colour="Red" />""", "Button", "Colour", "Colour", "Button has no parameter 'Colour'")]
    [InlineData("""<Label TextColour="Red">Hi</Label>""", "Label", "TextColour", "TextColour", "Label has no parameter 'TextColour'. Did you mean 'TextColor'?")]
    [InlineData("""<Toggle @bind-Value="isOn" />""", "Toggle", "Value", "@bind-Value", "Toggle has no parameter 'Value'")]
    [InlineData("""<Watchious.Controls.Button @onfocus="Go" />""", "Button", "onfocus", "@onfocus", "Button has no parameter 'onfocus'")]
    [InlineData("""<Button Text="@Texts["Go"]" Colour="Red" />""", "Button", "Colour", "Colour", "Button has no parameter 'Colour'")]
    [InlineData("""<Button Text="@Texts["a>b"]" Colour="Red" />""", "Button", "Colour", "Button", "Button has no parameter 'Colour'")]
    public async Task UnknownParameter_IsAnErrorAtItsPlace(string markup, string control, string name, string place, string message)
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            "\n" + markup,
            $"""
            __builder.OpenComponent<global::Watchious.Controls.{control}>(0);
            __builder.AddComponentParameter(1, "{name}", "x");
            __builder.CloseComponent();
            """);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS037");
        diagnostic.Severity.ShouldBe(DiagnosticSeverity.Error);
        diagnostic.GetMessage().ShouldBe(message);
        diagnostic.Location.GetLineSpan().Path.ShouldBe(Page);
        diagnostic.Location.GetLineSpan().StartLinePosition.Line.ShouldBe(1);
        ("\n" + markup).Substring(diagnostic.Location.SourceSpan.Start, diagnostic.Location.SourceSpan.Length).ShouldBe(place);
    }

    [Fact]
    public async Task UnknownParameterInABinding_IsOneError()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<Picker @bind-Selected="index" />""",
            """
            __builder.OpenComponent<global::Watchious.Controls.Picker>(0);
            __builder.AddComponentParameter(1, "Selected", 1);
            __builder.AddComponentParameter(2, "SelectedChanged", 2);
            __builder.CloseComponent();
            """);

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldBe("Picker has no parameter 'Selected'. Did you mean 'SelectedIndex'?");
    }

    [Fact]
    public async Task KnownParameter_InAnySpellingThatBlazorTakes_HasNoError()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<Image source="logo" Margin="4" />""",
            """
            __builder.OpenComponent<global::Watchious.Controls.Image>(0);
            __builder.AddComponentParameter(1, "source", "logo");
            __builder.AddComponentParameter(2, nameof(global::Watchious.Controls.Image.Margin), "4");
            __builder.CloseComponent();
            """);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task ParameterInAnotherControlsContent_BelongsToTheInnerOne()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<Card Title="A"><Label Title="B">Hi</Label></Card>""",
            """
            __builder.OpenComponent<global::Watchious.Controls.Card>(0);
            __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) => {
                __builder2.OpenComponent<global::Watchious.Controls.Label>(2);
                __builder2.AddComponentParameter(3, "Title", "B");
                __builder2.CloseComponent();
            }
            ));
            __builder.AddComponentParameter(4, "Title", "A");
            __builder.CloseComponent();
            """);

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldBe("Label has no parameter 'Title'");
    }

    [Fact]
    public async Task ContentOfAControlWithout_IsAnError()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<Button Text="Go" /><Button>Save</Button>""",
            """
            __builder.OpenComponent<global::Watchious.Controls.Button>(0);
            __builder.AddAttribute(1, "ChildContent", (global::Microsoft.AspNetCore.Components.RenderFragment)((__builder2) => {
                __builder2.AddContent(2, "Save");
            }
            ));
            __builder.CloseComponent();
            """);

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.GetMessage().ShouldBe("Button has no content of its own");
        diagnostic.Location.SourceSpan.Start.ShouldBe(21);
    }

    [Fact]
    public async Task ComponentThatTakesEveryName_HasNoError()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<Anything Colour="Red" />""",
            """
            __builder.OpenComponent<global::App.Anything>(0);
            __builder.AddComponentParameter(1, "Colour", "Red");
            __builder.CloseComponent();
            """);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task UnknownControl_IsAnErrorAtEachPlace()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<Apple.Gauge Value="0.4" />@* <Apple.Gauge /> *@<Apple.Gauge Value="0.5" />""",
            """
            __builder.OpenElement(0, "Apple.Gauge");
            __builder.AddAttribute(1, "Value", "0.4");
            __builder.CloseElement();
            __builder.OpenElement(2, "Apple.Gauge");
            __builder.CloseElement();
            """);

        // Assert
        diagnostics.Select(diagnostic => diagnostic.Id).ShouldBe(["WATCHIOUS037", "WATCHIOUS037"]);
        diagnostics.ShouldAllBe(diagnostic => diagnostic.GetMessage(null) == "There is no control 'Apple.Gauge'");
    }

    [Fact]
    public async Task HtmlElements_GiveAWarning()
    {
        // Act
        var diagnostics = await AnalyzeAsync(
            """<div><Label>@name</Label></div><p>Hello <b>you</b></p>""",
            """
            __builder.OpenElement(0, "div");
            __builder.CloseElement();
            __builder.AddMarkupContent(4, "<p>Hello <b>you</b></p>");
            """);

        // Assert
        diagnostics.ShouldAllBe(diagnostic => diagnostic.Id == "WATCHIOUS038" && diagnostic.Severity == DiagnosticSeverity.Warning);
        diagnostics.Select(diagnostic => diagnostic.GetMessage(null)).ShouldBe(
            [
                "A watch has no view for the HTML element <div>: use Watchious's controls",
                "A watch has no view for the HTML element <p>: use Watchious's controls",
                "A watch has no view for the HTML element <b>: use Watchious's controls",
            ],
            ignoreOrder: true);
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string markup, string code)
    {
        var generated = $$"""
            #pragma checksum "{{Page}}" "{8829d00f-11b8-4213-878b-770e8597ac16}" "00"
            namespace App
            {
                public class Anything : global::Microsoft.AspNetCore.Components.ComponentBase
                {
                    [global::Microsoft.AspNetCore.Components.Parameter(CaptureUnmatchedValues = true)]
                    public global::System.Collections.Generic.IReadOnlyDictionary<string, object> All { get; set; }
                }

                public class MainPage : global::Microsoft.AspNetCore.Components.ComponentBase
                {
                    protected override void BuildRenderTree(global::Microsoft.AspNetCore.Components.Rendering.RenderTreeBuilder __builder)
                    {
                        {{code}}
                    }
                }
            }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!).Split(Path.PathSeparator)
            .Concat([typeof(ComponentBase).Assembly.Location, typeof(Image).Assembly.Location])
            .DistinctBy(Path.GetFileName);
        var compilation = CSharpCompilation.Create(
            "App",
            [CSharpSyntaxTree.ParseText(generated, path: "MainPage_razor.g.cs", cancellationToken: TestContext.Current.CancellationToken)],
            references.Select(file => MetadataReference.CreateFromFile(file)),
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        compilation.GetDiagnostics(TestContext.Current.CancellationToken)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .ShouldBeEmpty();
        var options = new AnalyzerOptions([new RazorText(Page, markup)], new BuildProperties([]));
        return compilation
            .WithAnalyzers([new UnknownNameAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
