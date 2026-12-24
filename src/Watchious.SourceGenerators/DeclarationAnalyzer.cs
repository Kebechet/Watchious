using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using System.Reflection.Metadata;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Watchious.SourceGenerators;

// Warns when an app, or a library with its pages, uses a service without what the platform asks the app to declare. The
// SDK's Watchious.Sdk.Declarations.targets passes in what the app declares, and only for an app that is built for a watch.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class DeclarationAnalyzer : DiagnosticAnalyzer
{
    private const string LocationItem = "<WatchiousUsageDescription Include=\"Location\" Text=\"...\" />";
    private const string MotionItem = "<WatchiousUsageDescription Include=\"Motion\" Text=\"...\" />";
    private const string LocationKey = "NSLocationWhenInUseUsageDescription";
    private const string MotionKey = "NSMotionUsageDescription";
    private const string Essentials = "Watchious.Essentials";

    private static readonly DiagnosticDescriptor MissingDeclaration = new(
        "WATCHIOUS013",
        "Service without its declaration",
        "{0}{1} doesn't work on {2} until the app's project has {3}",
        "Watchious.Declarations",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For("WATCHIOUS013"),
        customTags: WellKnownDiagnosticTags.CompilationEnd);

    private static readonly Service[] Services =
    [
        new(Essentials, "IGeolocation", LocationItem, LocationKey, "android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION"),
        new(Essentials, "IPedometer", MotionItem, MotionKey, "android.permission.ACTIVITY_RECOGNITION"),
        new(Essentials, "ICompass", LocationItem, LocationKey),
        new(Essentials, "IBarometer", MotionItem, MotionKey),
        new("Watchious.Push", "IPushNotifications", "<WatchiousEntitlement Include=\"PushNotifications\" />", "aps-environment"),
    ];

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [MissingDeclaration];

    public override void Initialize(AnalysisContext context)
    {
        // A page's @inject is in the code that the Razor compiler generates.
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.Analyze | GeneratedCodeAnalysisFlags.ReportDiagnostics);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(Start);
    }

    private static void Start(CompilationStartAnalysisContext context)
    {
        var options = context.Options.AnalyzerConfigOptionsProvider.GlobalOptions;
        if (!options.TryGetValue("build_property.WatchiousDeclarationPlatform", out var platform) || platform.Length == 0)
        {
            return;
        }

        options.TryGetValue("build_property.WatchiousDeclarations", out var declarationList);
        var declarations = new HashSet<string>((declarationList ?? "").Split(','), StringComparer.Ordinal);
        AddPermissionAttributes(context.Compilation, declarations);
        var missing = Services.Where(service => service.IsMissing(platform, declarations)).ToImmutableArray();
        if (missing.IsEmpty)
        {
            return;
        }

        var uses = new ConcurrentBag<(Service Service, Location Location)>();
        context.RegisterSyntaxNodeAction(
            nodeContext =>
            {
                var name = (IdentifierNameSyntax)nodeContext.Node;
                var service = missing.FirstOrDefault(service => service.Name == name.Identifier.ValueText);
                if (service is null)
                {
                    return;
                }

                var symbol = nodeContext.SemanticModel.GetSymbolInfo(name, nodeContext.CancellationToken).Symbol;
                if (symbol?.Kind == SymbolKind.NamedType && symbol.ContainingNamespace.ToDisplayString() == service.Namespace)
                {
                    uses.Add((service, name.GetLocation()));
                }
            },
            SyntaxKind.IdentifierName);
        context.RegisterCompilationEndAction(endContext => Report(endContext, platform, missing, uses));
    }

    private static void Report(
        CompilationAnalysisContext context,
        string platform,
        ImmutableArray<Service> missing,
        IReadOnlyCollection<(Service Service, Location Location)> uses)
    {
        foreach (var service in missing)
        {
            var location = uses
                .Where(use => use.Service == service)
                .Select(use => use.Location)
                .OrderBy(location => location.GetMappedLineSpan().Path, StringComparer.Ordinal)
                .ThenBy(location => location.GetMappedLineSpan().StartLinePosition)
                .FirstOrDefault();
            if (location is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(MissingDeclaration, location, service.Name, "", platform, service.Item));
                continue;
            }

            var library = context.Compilation.References
                .Select(context.Compilation.GetAssemblyOrModuleSymbol)
                .OfType<IAssemblySymbol>()
                .FirstOrDefault(assembly => Uses(assembly, service));
            if (library is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(MissingDeclaration, Location.None, service.Name, $", which {library.Name} uses,", platform, service.Item));
            }
        }
    }

    // [assembly: UsesPermission("...")], .NET for Android's other way to declare a permission.
    private static void AddPermissionAttributes(Compilation compilation, HashSet<string> declarations)
    {
        foreach (var attribute in compilation.Assembly.GetAttributes())
        {
            if (attribute.AttributeClass?.ToDisplayString() != "Android.App.UsesPermissionAttribute")
            {
                continue;
            }

            declarations.UnionWith(attribute.ConstructorArguments.Select(argument => argument.Value).OfType<string>());
        }
    }

    private static bool Uses(IAssemblySymbol assembly, Service service)
    {
        // Null for a project that an editor has open, whose own build finds it.
        var metadata = assembly.GetMetadata();
        if (metadata is null)
        {
            return false;
        }

        var reader = metadata.GetModules()[0].GetMetadataReader();
        var isUsed = reader.TypeReferences.Any(handle => IsService(reader, handle, service));
        // Watchious's own host packages and the preview implement the services.
        return isUsed && !reader.TypeDefinitions
            .SelectMany(handle => reader.GetTypeDefinition(handle).GetInterfaceImplementations())
            .Select(handle => reader.GetInterfaceImplementation(handle).Interface)
            .Any(handle => handle.Kind == HandleKind.TypeReference && IsService(reader, (TypeReferenceHandle)handle, service));
    }

    private static bool IsService(MetadataReader reader, TypeReferenceHandle handle, Service service)
    {
        var type = reader.GetTypeReference(handle);
        return reader.StringComparer.Equals(type.Name, service.Name) && reader.StringComparer.Equals(type.Namespace, service.Namespace);
    }

    // Any one of the permissions is enough. Without permissions, the service needs no declaration on Wear OS.
    private sealed class Service(string @namespace, string name, string item, string appleKey, params string[] permissions)
    {
        public string Namespace { get; } = @namespace;

        public string Name { get; } = name;

        public string Item { get; } = item;

        public bool IsMissing(string platform, HashSet<string> declarations)
        {
            return platform == "watchOS"
                ? !declarations.Contains(appleKey)
                : permissions.Length > 0 && !permissions.Any(declarations.Contains);
        }
    }
}
