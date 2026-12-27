using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Watchious.SourceGenerators;

// Warns about a control in a .razor file that has no name, such as a Toggle: VoiceOver and TalkBack only say "off" or "3" for it.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ControlNameAnalyzer : DiagnosticAnalyzer
{
    private const string Id = "WATCHIOUS028";

    private static readonly DiagnosticDescriptor NoName = new(
        Id,
        "Control without a name",
        "VoiceOver and TalkBack can't say what this {0} is for: give it {1}",
        "Watchious.Controls",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(Id));

    // Not a type argument in C#, as in List<Toggle>. A > in a quoted value doesn't end the tag.
    private static readonly Regex Control = new(
        @"(?<!\w)<(?<type>Toggle|CheckBox|RadioButton|Slider|Stepper)(?=[\s/>])(?<attributes>(?:[^>""']|""[^""]*""|'[^']*')*)>(?<content>(?<!/>)(?!\s*</))?");

    private static readonly Regex QuotedValue = new(@"""[^""]*""|'[^']*'");

    private static readonly Regex Name = new(@"(?<![\w-])(Text|Description|IsAccessibilityHidden|@bind-Text|@attributes)\s*=");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [NoName];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.GetTypeByMetadataName("Watchious.Controls.Toggle") is not null)
        {
            context.RegisterAdditionalFileAction(Check);
        }
    }

    private static void Check(AdditionalFileAnalysisContext context)
    {
        var file = context.AdditionalFile;
        var text = RazorMarkup.Read(file, context.CancellationToken);
        if (text is null)
        {
            return;
        }

        foreach (var control in Control.Matches(RazorMarkup.WithoutComments(text)).Cast<Match>())
        {
            var type = control.Groups["type"].Value;
            var attributes = QuotedValue.Replace(control.Groups["attributes"].Value, "");
            // A Stepper's content is said as its name.
            var hasNamingContent = type == "Stepper" && control.Groups["content"].Success;
            if (!Name.IsMatch(attributes) && !hasNamingContent)
            {
                var advice = type is "Toggle" or "CheckBox" or "RadioButton" ? "a Text, or a Description if the page shows its text elsewhere" : "a Description";
                context.ReportDiagnostic(Diagnostic.Create(NoName, RazorMarkup.LocationOf(control, file, text), type, advice));
            }
        }
    }
}
