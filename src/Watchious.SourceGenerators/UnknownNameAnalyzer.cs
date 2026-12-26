using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Watchious.SourceGenerators;

// Finds controls and parameters in .razor files that don't exist. Razor compiles both: an unknown control as an HTML element, and
// an unknown parameter as one with that name, which Blazor misses only when it draws the page.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class UnknownNameAnalyzer : DiagnosticAnalyzer
{
    private const string UnknownNameId = "WATCHIOUS037";
    private const string HtmlElementId = "WATCHIOUS038";
    private const string ParameterAttribute = "Microsoft.AspNetCore.Components.ParameterAttribute";
    private const string ChildContent = "ChildContent";

    private static readonly DiagnosticDescriptor UnknownName = new(
        UnknownNameId,
        "Control or parameter that doesn't exist",
        "{0}",
        "Watchious.Controls",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(UnknownNameId));

    private static readonly DiagnosticDescriptor HtmlElement = new(
        HtmlElementId,
        "HTML element on a watch",
        "A watch has no view for the HTML element <{0}>: use Watchious's controls",
        "Watchious.Controls",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(HtmlElementId));

    private static readonly Regex ElementInMarkup = new(@"<(?<name>[A-Za-z][\w.-]*)");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [UnknownName, HtmlElement];

    public override void Initialize(AnalysisContext context)
    {
        // What Razor made of a page is generated code.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        if (context.Compilation.GetTypeByMetadataName("Watchious.Controls.View") is null)
        {
            return;
        }

        var pages = context.Options.AdditionalFiles
            .Where(file => file.Path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase))
            .GroupBy(file => file.Path)
            .ToImmutableDictionary(files => files.Key, files => files.First());
        context.RegisterSemanticModelAction(model => Check(model, pages));
    }

    private static void Check(SemanticModelAnalysisContext context, ImmutableDictionary<string, AdditionalText> pages)
    {
        var root = context.SemanticModel.SyntaxTree.GetRoot(context.CancellationToken);
        var page = PageOf(root, pages);
        var text = page?.GetText(context.CancellationToken);
        if (page is null || text is null)
        {
            return;
        }

        var markup = RazorMarkup.WithoutComments(text);
        var found = new HashSet<(string Control, string? Name)>();
        var unknown = new HashSet<(string Control, string Name)>();
        // The control or element that is open, innermost last. Null for an element.
        var open = new Stack<TypeSyntax?>();
        foreach (var call in root.DescendantNodes().OfType<InvocationExpressionSyntax>())
        {
            if (call.Expression is not MemberAccessExpressionSyntax member)
            {
                continue;
            }

            switch (member.Name.Identifier.Text)
            {
                case "OpenComponent":
                    open.Push(member.Name is GenericNameSyntax generic ? generic.TypeArgumentList.Arguments[0] : null);
                    break;
                case "OpenElement":
                    open.Push(null);
                    CheckElement(TextAt(call, 1));
                    break;
                case "CloseComponent" or "CloseElement" when open.Count > 0:
                    open.Pop();
                    break;
                case "AddMarkupContent":
                    foreach (Match element in ElementInMarkup.Matches(TextAt(call, 1) ?? ""))
                    {
                        CheckElement(element.Groups["name"].Value);
                    }

                    break;
                case "AddComponentParameter" or "AddAttribute" when open.Count > 0 && open.Peek() is not null:
                    CheckParameter(open.Peek()!, TextAt(call, 1));
                    break;
            }
        }

        void CheckElement(string? name)
        {
            if (string.IsNullOrEmpty(name) || !found.Add((name!, null)))
            {
                return;
            }

            // As Razor tells its own warning RZ10012 from an element.
            var isControl = char.IsUpper(name![0]);
            foreach (var place in PlacesOf(markup, name))
            {
                var location = RazorMarkup.LocationOf(SpanOfName(place), page, text);
                context.ReportDiagnostic(isControl
                    ? Diagnostic.Create(UnknownName, location, $"There is no control '{name}'")
                    : Diagnostic.Create(HtmlElement, location, name));
            }
        }

        void CheckParameter(TypeSyntax control, string? name)
        {
            if (name is null || context.SemanticModel.GetTypeInfo(control, context.CancellationToken).Type is not INamedTypeSymbol type
                || type.TypeKind == TypeKind.Error || !found.Add((type.Name, name)))
            {
                return;
            }

            var parameters = ParametersOf(type, context.CancellationToken);
            if (parameters is null || parameters.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                return;
            }

            // The second half of a @bind- whose first half was just reported.
            unknown.Add((type.Name, name));
            if (name.EndsWith("Changed", StringComparison.Ordinal) && unknown.Contains((type.Name, name.Substring(0, name.Length - "Changed".Length))))
            {
                return;
            }

            var isContent = name == ChildContent;
            var suggestion = isContent ? null : Closest(name, parameters);
            var message = isContent
                ? $"{type.Name} has no content of its own"
                : $"{type.Name} has no parameter '{name}'" + (suggestion is null ? "" : $". Did you mean '{suggestion}'?");
            var tags = PlacesOf(markup, type.Name).ToList();
            var places = isContent
                ? tags.Where(tag => tag.Groups["end"].Value == ">").Select(SpanOfName)
                : tags.Select(tag => SpanOfAttribute(tag, name)).OfType<TextSpan>();
            // An attribute after C# with quotes in it isn't found by its text.
            foreach (var place in places.DefaultIfEmpty(tags.Select(SpanOfName).FirstOrDefault()))
            {
                context.ReportDiagnostic(Diagnostic.Create(UnknownName, RazorMarkup.LocationOf(place, page, text), message));
            }
        }
    }

    // Razor starts the code that it makes of a page with '#pragma checksum "C:\app\MainPage.razor" ...'.
    private static AdditionalText? PageOf(SyntaxNode root, ImmutableDictionary<string, AdditionalText> pages)
    {
        var checksum = root.GetFirstDirective(directive => directive.IsKind(SyntaxKind.PragmaChecksumDirectiveTrivia)) as PragmaChecksumDirectiveTriviaSyntax;
        return checksum is not null && pages.TryGetValue(checksum.File.ValueText, out var page) ? page : null;
    }

    // Null for nameof(...), as which Razor writes a parameter that it knows.
    private static string? TextAt(InvocationExpressionSyntax call, int argument)
    {
        return call.ArgumentList.Arguments.Count > argument
            && call.ArgumentList.Arguments[argument].Expression is LiteralExpressionSyntax literal && literal.IsKind(SyntaxKind.StringLiteralExpression)
            ? literal.Token.ValueText
            : null;
    }

    // Null for a component that takes every name.
    private static List<string>? ParametersOf(INamedTypeSymbol component, CancellationToken cancellationToken)
    {
        var names = new List<string>();
        for (INamedTypeSymbol? type = component; type is not null; type = type.BaseType)
        {
            cancellationToken.ThrowIfCancellationRequested();
            foreach (var property in type.GetMembers().OfType<IPropertySymbol>())
            {
                var parameter = property.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.ToDisplayString() == ParameterAttribute);
                if (parameter is null)
                {
                    continue;
                }

                if (parameter.NamedArguments.Any(argument => argument.Key == "CaptureUnmatchedValues" && argument.Value.Value is true))
                {
                    return null;
                }

                names.Add(property.Name);
            }
        }

        return names;
    }

    // Tags with the name, also with its namespace before it. Not a type argument in C#, as in List<Toggle>.
    private static IEnumerable<Match> PlacesOf(string markup, string name)
    {
        return Regex.Matches(
            markup,
            $@"(?<!\w)<(?:[\w.]+\.)?(?<name>{Regex.Escape(name)})(?=[\s/>])(?<attributes>(?:[^>""']|""[^""]*""|'[^']*')*?)(?<end>/?>)").Cast<Match>();
    }

    private static TextSpan SpanOfName(Match tag)
    {
        return new TextSpan(tag.Groups["name"].Index, tag.Groups["name"].Length);
    }

    private static TextSpan? SpanOfAttribute(Match tag, string name)
    {
        var attributes = tag.Groups["attributes"];
        // Without what is in quotes, which can hold the same word.
        var names = Regex.Replace(attributes.Value, @"""[^""]*""|'[^']*'", value => new string(' ', value.Length));
        var attribute = Regex.Match(names, $@"(?<![\w-])@?(?:bind-)?{Regex.Escape(name)}(?![\w-])", RegexOptions.IgnoreCase);
        return attribute.Success ? new TextSpan(attributes.Index + attribute.Index, attribute.Length) : null;
    }

    private static string? Closest(string name, List<string> parameters)
    {
        return parameters.FirstOrDefault(parameter => parameter.StartsWith(name, StringComparison.OrdinalIgnoreCase))
            ?? parameters.Select(parameter => (parameter, distance: Distance(name.ToLowerInvariant(), parameter.ToLowerInvariant())))
                .Where(candidate => candidate.distance <= Math.Min(2, name.Length / 3))
                .OrderBy(candidate => candidate.distance)
                .Select(candidate => candidate.parameter)
                .FirstOrDefault();
    }

    // How many letters have to change (Levenshtein).
    private static int Distance(string first, string second)
    {
        var row = Enumerable.Range(0, second.Length + 1).ToArray();
        for (var i = 1; i <= first.Length; i++)
        {
            var diagonal = row[0];
            row[0] = i;
            for (var j = 1; j <= second.Length; j++)
            {
                var change = diagonal + (first[i - 1] == second[j - 1] ? 0 : 1);
                diagonal = row[j];
                row[j] = Math.Min(change, Math.Min(row[j], row[j - 1]) + 1);
            }
        }

        return row[second.Length];
    }
}
