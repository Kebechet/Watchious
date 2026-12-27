using System;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Watchious.SourceGenerators;

// Warns about a MaterialIcon in a .razor file or in C# whose name is known only at run time. The SDK keeps the icons that .razor
// and .cs files name (_WatchiousFindMaterialIcons in Watchious.Sdk.targets), and R8 drops every other one from a Release build.
// Warns as well about a name that Compose doesn't have, there and in the app's WatchiousMaterialIcon items.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MaterialIconAnalyzer : DiagnosticAnalyzer
{
    private const string Id = "WATCHIOUS016";
    private const string MissingId = "WATCHIOUS039";

    private static readonly DiagnosticDescriptor UnknownIcon = new(
        Id,
        "Material icon known only at run time",
        "The build can't tell which icon this MaterialIcon names, so a Release build for Wear OS doesn't have it: add <WatchiousMaterialIcon Include=\"...\" /> to the app's project for each icon it can be",
        "Watchious.Controls",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(Id));

    private static readonly DiagnosticDescriptor MissingIcon = new(
        MissingId,
        "Material icon that Compose doesn't have",
        "Compose has no Material icon '{0}', so a Wear OS watch doesn't show it: {1}",
        "Watchious.Controls",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(MissingId));

    // An attribute with a C# expression: MaterialIcon="@name", but not C#'s own MaterialIcon = @"Hiking".
    private static readonly Regex Expression = new(@"(?<![\w-])MaterialIcon\s*=\s*[""']?@(?!"")");

    private static readonly Regex Name = new(@"(?<![\w-])MaterialIcon\s*=\s*@?(?:""([\w -]+)""|'([\w -]+)')");

    private static readonly Lazy<MaterialIconNames> Names = new(() => new MaterialIconNames());

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [UnknownIcon, MissingIcon];

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
        context.RegisterCompilationAction(CheckList);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (IsForWatchOS(context.Options) || context.Compilation.GetTypeByMetadataName("Watchious.Controls.Image") is null)
        {
            return;
        }

        var hasList = ReadList(context.Options).Length > 0;
        context.RegisterAdditionalFileAction(file => Check(file, hasList));
        context.RegisterSyntaxNodeAction(node => CheckCode(node, hasList), SyntaxKind.SimpleAssignmentExpression);
    }

    // Of a control or of a ComplicationEntry of Watchious.Glance.
    private static void CheckCode(SyntaxNodeAnalysisContext context, bool hasList)
    {
        var assignment = (AssignmentExpressionSyntax)context.Node;
        var name = assignment.Left is MemberAccessExpressionSyntax member ? member.Name : assignment.Left;
        if (name.ToString() != "MaterialIcon" || !IsOfWatchious(context.SemanticModel.GetSymbolInfo(name, context.CancellationToken).Symbol)
            || assignment.Right.IsKind(SyntaxKind.NullLiteralExpression))
        {
            return;
        }

        if (!assignment.Right.IsKind(SyntaxKind.StringLiteralExpression))
        {
            if (!hasList)
            {
                context.ReportDiagnostic(Diagnostic.Create(UnknownIcon, assignment.GetLocation()));
            }

            return;
        }

        var icon = ((LiteralExpressionSyntax)assignment.Right).Token.ValueText;
        if (!Names.Value.Contains(icon))
        {
            context.ReportDiagnostic(Missing(icon, assignment.GetLocation()));
        }
    }

    private static bool IsOfWatchious(ISymbol? property)
    {
        return property?.ContainingNamespace.ToDisplayString().StartsWith("Watchious.", StringComparison.Ordinal) is true;
    }

    private static bool IsForWatchOS(AnalyzerOptions options)
    {
        return options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.WatchiousTargetPlatform", out var platform)
            && platform == "watchos";
    }

    private static string[] ReadList(AnalyzerOptions options)
    {
        return options.AnalyzerConfigOptionsProvider.GlobalOptions.TryGetValue("build_property.WatchiousMaterialIconNames", out var names)
            ? names.Split(['|'], StringSplitOptions.RemoveEmptyEntries)
            : [];
    }

    private static void CheckList(CompilationAnalysisContext context)
    {
        if (IsForWatchOS(context.Options))
        {
            return;
        }

        foreach (var name in ReadList(context.Options).Where(name => !Names.Value.Contains(name)))
        {
            context.ReportDiagnostic(Missing(name, Location.None));
        }
    }

    private static Diagnostic Missing(string name, Location location)
    {
        var spelling = Names.Value.FindSpelling(name);
        return Diagnostic.Create(
            MissingIcon,
            location,
            name,
            spelling is null ? "it can be one of Google's newer Material Symbols, which aren't Material icons" : $"it is called '{spelling}' there");
    }

    private static void Check(AdditionalFileAnalysisContext context, bool hasList)
    {
        var file = context.AdditionalFile;
        var text = RazorMarkup.Read(file, context.CancellationToken);
        if (text is null)
        {
            return;
        }

        var markup = RazorMarkup.WithoutComments(text);
        if (!hasList)
        {
            foreach (var icon in Expression.Matches(markup).Cast<Match>())
            {
                context.ReportDiagnostic(Diagnostic.Create(UnknownIcon, RazorMarkup.LocationOf(icon, file, text)));
            }
        }

        foreach (var icon in Name.Matches(markup).Cast<Match>())
        {
            var name = icon.Groups[1].Success ? icon.Groups[1].Value : icon.Groups[2].Value;
            if (!Names.Value.Contains(name))
            {
                context.ReportDiagnostic(Missing(name, RazorMarkup.LocationOf(icon, file, text)));
            }
        }
    }
}
