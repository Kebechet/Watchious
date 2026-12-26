using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Watchious.SourceGenerators;

// Warns about iPhone APIs in an app for the Apple Watch. The app is built with .NET for iOS's C# bindings, which have all of them, so
// the compiler accepts one that watchOS doesn't have. MissingOnWatchOS.txt lists those.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MissingOnWatchOSAnalyzer : DiagnosticAnalyzer
{
    private const string Id = "WATCHIOUS035";
    private const string Bindings = "Microsoft.iOS";

    private static readonly DiagnosticDescriptor MissingApi = new(
        Id,
        "iPhone API on an Apple Watch",
        "{0} is an API of the iPhone that Apple doesn't offer on watchOS: the app builds, but the call can fail, end the app or do nothing",
        "Watchious.Platforms",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(Id));

    private static readonly Lazy<HashSet<string>> Table = new(ReadTable);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [MissingApi];

    public override void Initialize(AnalysisContext context)
    {
        // The code of a .razor page is in the code that the Razor compiler generates.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        if (options.TryGetValue("build_property.WatchiousTargetPlatform", out var platform) && platform == "watchos")
        {
            context.RegisterOperationAction(
                Check,
                OperationKind.ObjectCreation,
                OperationKind.Invocation,
                OperationKind.PropertyReference,
                OperationKind.FieldReference,
                OperationKind.MethodReference,
                OperationKind.EventReference);
            context.RegisterSymbolAction(CheckBaseClass, SymbolKind.NamedType);
        }
    }

    private static void Check(OperationAnalysisContext context)
    {
        ISymbol? member = context.Operation switch
        {
            IObjectCreationOperation creation => creation.Constructor,
            IInvocationOperation invocation => invocation.TargetMethod,
            IMemberReferenceOperation reference => reference.Member,
            _ => null,
        };
        // The compiler puts a constant's value into the app.
        if (member?.ContainingAssembly?.Name != Bindings || member is IFieldSymbol { IsConst: true })
        {
            return;
        }

        // Nobody has an object of a class that isn't there, so its own members need no warnings beside the one for creating it.
        var isCreated = context.Operation.Kind == OperationKind.ObjectCreation;
        string? name = null;
        if ((isCreated || member.IsStatic) && IsMissing(member.ContainingType))
        {
            name = FullName(member.ContainingType);
        }
        else if (IsMissing(member))
        {
            name = isCreated ? $"This constructor of {member.ContainingType.Name}" : $"{member.ContainingType.Name}.{member.Name}";
        }

        if (name is not null)
        {
            context.ReportDiagnostic(Diagnostic.Create(MissingApi, context.Operation.Syntax.GetLocation(), name));
        }
    }

    private static void CheckBaseClass(SymbolAnalysisContext context)
    {
        var type = (INamedTypeSymbol)context.Symbol;
        if (type.BaseType?.ContainingAssembly?.Name == Bindings && IsMissing(type.BaseType))
        {
            context.ReportDiagnostic(Diagnostic.Create(MissingApi, type.Locations[0], FullName(type.BaseType)));
        }
    }

    private static bool IsMissing(INamedTypeSymbol type)
    {
        // The enums and structs are .NET's own.
        return type.TypeKind is TypeKind.Class or TypeKind.Interface
            && (Table.Value.Contains(type.ContainingNamespace.ToDisplayString() + ".*") || Table.Value.Contains(FullName(type)));
    }

    private static bool IsMissing(ISymbol member)
    {
        return member switch
        {
            IMethodSymbol method => IsMissing(method),
            IPropertySymbol property => IsMissing(property.GetMethod) || IsMissing(property.SetMethod),
            _ => false,
        };
    }

    private static bool IsMissing(IMethodSymbol? method)
    {
        var export = method?.GetAttributes().FirstOrDefault(attribute => attribute.AttributeClass?.Name == "ExportAttribute");
        if (method is null)
        {
            return false;
        }

        var type = FullName(method.ContainingType);
        return export is null || export.ConstructorArguments.Length == 0
            ? Table.Value.Contains($"{type}.{method.Name}")
            : Table.Value.Contains($"{type} {(method.IsStatic ? "+" : "-")}{export.ConstructorArguments[0].Value}");
    }

    private static string FullName(INamedTypeSymbol type)
    {
        return type.OriginalDefinition.ToDisplayString(SymbolDisplayFormat.CSharpErrorMessageFormat);
    }

    private static HashSet<string> ReadTable()
    {
        using var stream = typeof(MissingOnWatchOSAnalyzer).Assembly.GetManifestResourceStream("MissingOnWatchOS.txt")!;
        using var reader = new StreamReader(stream);
        var table = new HashSet<string>(StringComparer.Ordinal);
        while (!reader.EndOfStream)
        {
            table.Add(reader.ReadLine()!);
        }

        return table;
    }
}
