using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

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

    private static readonly Regex Comment = new(@"@\*.*?\*@|<!--.*?-->", RegexOptions.Singleline);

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
        var text = file.Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase) ? file.GetText(context.CancellationToken) : null;
        if (text is null)
        {
            return;
        }

        var markup = Comment.Replace(text.ToString(), comment => new string(' ', comment.Length));
        foreach (var match in Expression.Matches(markup).Cast<Match>())
        {
            var span = new TextSpan(match.Index, match.Length);
            context.ReportDiagnostic(Diagnostic.Create(UnknownIcon, Location.Create(file.Path, span, text.Lines.GetLinePositionSpan(span))));
        }
    }
}
