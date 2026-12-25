using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Watchious.SourceGenerators;

// Warns about a Toggle in a .razor file that has no name: VoiceOver and TalkBack only say "off" for it.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class ToggleNameAnalyzer : DiagnosticAnalyzer
{
    private const string Id = "WATCHIOUS028";

    private static readonly DiagnosticDescriptor NoName = new(
        Id,
        "Toggle without a name",
        "VoiceOver and TalkBack can't say what this Toggle is for: give it a Text, or a Description if the page shows its text elsewhere",
        "Watchious.Controls",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(Id));

    // Not a type argument in C#, as in List<Toggle>. A > in a quoted value doesn't end the tag.
    private static readonly Regex Toggle = new(@"(?<!\w)<Toggle(?=[\s/>])(?<attributes>(?:[^>""']|""[^""]*""|'[^']*')*)>");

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

        foreach (var toggle in Toggle.Matches(RazorMarkup.WithoutComments(text)).Cast<Match>())
        {
            var attributes = QuotedValue.Replace(toggle.Groups["attributes"].Value, "");
            if (!Name.IsMatch(attributes))
            {
                context.ReportDiagnostic(Diagnostic.Create(NoName, RazorMarkup.LocationOf(toggle, file, text)));
            }
        }
    }
}
