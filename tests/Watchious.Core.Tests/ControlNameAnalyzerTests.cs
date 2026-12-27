using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.Controls;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warning for a control that a screen reader has no name for.
public class ControlNameAnalyzerTests
{
    [Theory]
    [InlineData("""<Toggle @bind-IsOn="isOn" />""")]
    [InlineData("""<Toggle IsOn="isOn" IsOnChanged="@(isOn => Text = "on")" />""")]
    [InlineData("""<Toggle IsOn="@(count > 3)" AutomationId="Text" />""")]
    [InlineData("<Toggle\n    @bind-IsOn=\"isOn\"\n    BackgroundColor=\"Colors.Red\"></Toggle>")]
    [InlineData("""<CheckBox @bind-IsChecked="isOn" OnClick="Open" />""")]
    [InlineData("""<RadioButton Value="Unit.Miles" />""")]
    [InlineData("""<Slider @bind-Value="volume" />""")]
    [InlineData("""<Stepper @bind-Value="reps" />""")]
    [InlineData("<Stepper @bind-Value=\"reps\">\n</Stepper>")]
    public async Task ControlWithoutAName_Warns(string markup)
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
    [InlineData("""<CheckBox Text="Monday" @bind-IsChecked="isOn" />""")]
    [InlineData("""<RadioButton Value="Unit.Miles" Description="Miles" />""")]
    [InlineData("""<RadioButtonGroup @bind-SelectedValue="unit"></RadioButtonGroup>""")]
    [InlineData("""<Slider @bind-Value="volume" Description="Volume" />""")]
    [InlineData("""<Stepper @bind-Value="reps"><Label>@reps reps</Label></Stepper>""")]
    [InlineData("""<ToggleRow @bind-IsOn="isOn" />""")]
    [InlineData("""@* <Toggle @bind-IsOn="isOn" /> *@""")]
    [InlineData("""@code { private List<Toggle> toggles = []; }""")]
    public async Task ControlWithAName_IsFine(string markup)
    {
        // Act
        var diagnostics = await AnalyzeAsync(markup);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    [Fact]
    public async Task Warning_NamesTheControl()
    {
        // Act
        var diagnostics = await AnalyzeAsync("""<Slider @bind-Value="volume" />""");

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldBe("VoiceOver and TalkBack can't say what this Slider is for: give it a Description");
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
            .WithAnalyzers([new ControlNameAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
