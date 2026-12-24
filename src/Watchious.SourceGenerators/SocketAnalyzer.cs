using System.Collections.Generic;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Watchious.SourceGenerators;

// Warns about .NET's own sockets in an app for the Apple Watch, where BSD sockets don't work at all
// (https://developer.apple.com/documentation/technotes/tn3135-low-level-networking-on-watchos). The simulator allows them,
// so such code works until it runs on a watch.
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class SocketAnalyzer : DiagnosticAnalyzer
{
    private const string Id = "WATCHIOUS023";

    private static readonly DiagnosticDescriptor NoSockets = new(
        Id,
        "Sockets on an Apple Watch",
        "{0} works in the simulator but not on an Apple Watch, where .NET's sockets have no network: use HttpClient, which goes through URLSession",
        "Watchious.Platforms",
        DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        helpLinkUri: HelpLinks.For(Id));

    // ClientWebSocket connects through a SocketsHttpHandler.
    private static readonly HashSet<string> Types = new()
    {
        "System.Net.Http.SocketsHttpHandler",
        "System.Net.Sockets.Socket",
        "System.Net.Sockets.TcpClient",
        "System.Net.Sockets.TcpListener",
        "System.Net.Sockets.UdpClient",
        "System.Net.WebSockets.ClientWebSocket",
    };

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } = [NoSockets];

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
            context.RegisterOperationAction(Check, OperationKind.ObjectCreation);
        }
    }

    private static void Check(OperationAnalysisContext context)
    {
        var type = ((IObjectCreationOperation)context.Operation).Type;
        if (type is not null && Types.Contains(type.ToDisplayString()))
        {
            context.ReportDiagnostic(Diagnostic.Create(NoSockets, context.Operation.Syntax.GetLocation(), type.Name));
        }
    }
}
