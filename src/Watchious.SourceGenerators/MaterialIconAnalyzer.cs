using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Watchious.SourceGenerators;

// Warns about a MaterialIcon in a .razor file whose name is known only at run time. The SDK keeps the icons that .razor
// files name (_WatchiousFindMaterialIcons in Watchious.Sdk.targets), and R8 drops every other one from a Release build.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MaterialIconAnalyzer : DiagnosticAnalyzer
{
    private const string Id = "WATCHIOUS016";

    private static readonly DiagnosticDescriptor UnknownIcon = new(
        Id,
        "Material icon known only at run time",
        "The build can't tell which icon this MaterialIcon names, so a Release build for Wear OS doesn't have it: add <WatchiousMaterialIcon Include=\"...\" /> to the app's project for each icon it can be",
        "Watchious.Controls",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(Id));

    // An attribute with a C# expression: MaterialIcon="@name", but not C#'s own MaterialIcon = @"Hiking".
    private static readonly Regex Expression = new(@"(?<![\w-])MaterialIcon\s*=\s*[""']?@(?!"")");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [UnknownIcon];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        var isForWatchOS = options.TryGetValue("build_property.WatchiousTargetPlatform", out var platform) && platform == "watchos";
        var listsIcons = options.TryGetValue("build_property.WatchiousListsMaterialIcons", out var lists) && lists == "true";
        if (isForWatchOS || listsIcons || context.Compilation.GetTypeByMetadataName("Watchious.Controls.Image") is null)
        {
            return;
        }

        context.RegisterAdditionalFileAction(Check);
    }

    private static void Check(AdditionalFileAnalysisContext context)
    {
        var file = context.AdditionalFile;
        var text = RazorMarkup.Read(file, context.CancellationToken);
        if (text is null)
        {
            return;
        }

        foreach (var icon in Expression.Matches(RazorMarkup.WithoutComments(text)).Cast<Match>())
        {
            context.ReportDiagnostic(Diagnostic.Create(UnknownIcon, RazorMarkup.LocationOf(icon, file, text)));
        }
    }
}
