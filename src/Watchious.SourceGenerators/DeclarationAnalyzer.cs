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
    private const string BackgroundLocation = "WatchiousBackgroundLocation";
    private const string Essentials = "Watchious.Essentials";

    private const string BluetoothItem = "<WatchiousUsageDescription Include=\"Bluetooth\" Text=\"...\" />";
    private const string BluetoothKey = "NSBluetoothAlwaysUsageDescription";
    private const string Bluetooth = "Watchious.Bluetooth";

    private const string Maps = "Watchious.Controls.Maps";

    private const string Glance = "Watchious.Glance";
    private const string Relevance = "GlanceRelevance";
    private const string CardLocationItem = "<WatchiousGlanceCard Include=\"...\" UsesLocation=\"true\" />";
    private const string CardLocationKey = "NSWidgetWantsLocation";
    private const string HealthReadItem = "<WatchiousUsageDescription Include=\"HealthRead\" Text=\"...\" />";
    private const string HealthReadKey = "NSHealthShareUsageDescription";

    private const string MicrophoneItem = "<WatchiousUsageDescription Include=\"Microphone\" Text=\"...\" />";
    private const string MicrophoneKey = "NSMicrophoneUsageDescription";
    private const string BackgroundRecording = "WatchiousBackgroundRecording";
    private const string Audio = "Watchious.Audio";

    // They ask for the location only in some apps: that records routes, which the health package says itself, or whose map shows
    // the user, which the services below are about. Bluetooth does on Wear OS 3, for which its own declaration is enough. The audio
    // package asks for the microphone only in an app that records.
    private static readonly string[] PackagesThatMayAsk = ["Watchious.Health", Audio, Bluetooth, Maps];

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
        new(Essentials, "BackgroundListening", $"<{BackgroundLocation}>true</{BackgroundLocation}>", BackgroundLocation, BackgroundLocation) { Interface = "IGeolocation" },
        new(Essentials, "IPedometer", MotionItem, MotionKey, "android.permission.ACTIVITY_RECOGNITION"),
        new(Essentials, "ICompass", LocationItem, LocationKey),
        new(Essentials, "IBarometer", MotionItem, MotionKey),
        new(Essentials, "IAltimeter", MotionItem, MotionKey),
        new(Essentials, "LocationWhenInUse", LocationItem, LocationKey, "android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION") { IsPermission = true },
        new(Essentials, "LocationAlways", "<WatchiousUsageDescription Include=\"LocationAlways\" Text=\"...\" />", "NSLocationAlwaysAndWhenInUseUsageDescription", "android.permission.ACCESS_BACKGROUND_LOCATION") { IsPermission = true },
        new(Essentials, "Microphone", MicrophoneItem, MicrophoneKey, "android.permission.RECORD_AUDIO") { IsPermission = true },
        new(Essentials, "Bluetooth", BluetoothItem, BluetoothKey, "android.permission.BLUETOOTH_CONNECT", "android.permission.BLUETOOTH_SCAN") { IsPermission = true },
        new(Essentials, "Motion", MotionItem, MotionKey, "android.permission.ACTIVITY_RECOGNITION") { IsPermission = true },
        // The compiler writes nameof(Map.IsShowingUser) for one in a page. Nothing is left of that in a library that is built.
        new(Maps, "IsShowingUser", LocationItem, LocationKey, "android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION") { MemberOf = "Map" },
        new(Maps, "IsFollowingUser", LocationItem, LocationKey, "android.permission.ACCESS_FINE_LOCATION", "android.permission.ACCESS_COARSE_LOCATION") { MemberOf = "Map" },
        // The item's UsesLocation needs the location's text, which the build says itself.
        new(Glance, "Near", CardLocationItem, CardLocationKey) { MemberOf = Relevance },
        new(Glance, "AtHome", CardLocationItem, CardLocationKey) { MemberOf = Relevance },
        new(Glance, "AtWork", CardLocationItem, CardLocationKey) { MemberOf = Relevance },
        new(Glance, "AtSchool", CardLocationItem, CardLocationKey) { MemberOf = Relevance },
        new(Glance, "DuringCommute", CardLocationItem, CardLocationKey) { MemberOf = Relevance },
        new(Glance, "AtWakeUp", HealthReadItem, HealthReadKey) { MemberOf = Relevance },
        new(Glance, "AtBedtime", HealthReadItem, HealthReadKey) { MemberOf = Relevance },
        new(Glance, "DuringWorkout", HealthReadItem, HealthReadKey) { MemberOf = Relevance },
        new(Audio, "CreateRecorder", MicrophoneItem, MicrophoneKey, "android.permission.RECORD_AUDIO") { MemberOf = "IAudioManager", TypeInLibraries = "IAudioRecorder" },
        new(Audio, "BackgroundRecording", $"<{BackgroundRecording}>true</{BackgroundRecording}>", BackgroundRecording, BackgroundRecording) { Interface = "IAudioManager" },
        new(Bluetooth, "IBluetooth", BluetoothItem, BluetoothKey, "android.permission.BLUETOOTH_CONNECT", "android.permission.BLUETOOTH_SCAN"),
        new("Watchious.Push", "IPushNotifications", "<WatchiousEntitlement Include=\"PushNotifications\" />", "aps-environment"),
        new("Watchious.FoundationModels", "IPrivateCloudCompute", "<WatchiousEntitlement Include=\"PrivateCloudCompute\" />", "com.apple.developer.private-cloud-compute"),
        new("Watchious.Authentication", "IAppleSignInAuthenticator", "<WatchiousEntitlement Include=\"SignInWithApple\" />", "com.apple.developer.applesignin"),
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
                if (symbol is not null
                    && symbol.Kind == SymbolKind.NamedType == (service.MemberOf is null)
                    && symbol.ContainingNamespace.ToDisplayString() == service.Namespace
                    && symbol.ContainingType?.Name == service.ContainingType)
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
                context.ReportDiagnostic(Diagnostic.Create(MissingDeclaration, location, service.DisplayName, "", platform, service.Item));
                continue;
            }

            var library = context.Compilation.References
                .Select(context.Compilation.GetAssemblyOrModuleSymbol)
                .OfType<IAssemblySymbol>()
                .FirstOrDefault(assembly => !PackagesThatMayAsk.Contains(assembly.Name) && Uses(assembly, service));
            if (library is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(MissingDeclaration, Location.None, service.DisplayName, $", which {library.Name} uses,", platform, service.Item));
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
        // Watchious's own host packages and the preview implement the services, and IPermissions for the permissions.
        return isUsed && !reader.TypeDefinitions
            .SelectMany(handle => reader.GetTypeDefinition(handle).GetInterfaceImplementations())
            .Select(handle => reader.GetInterfaceImplementation(handle).Interface)
            .Any(handle => handle.Kind == HandleKind.TypeReference && IsType(reader, (TypeReferenceHandle)handle, service.Namespace, service.Interface));
    }

    private static bool IsService(MetadataReader reader, TypeReferenceHandle handle, Service service)
    {
        if (!service.IsPermission)
        {
            return service.TypeInLibraries is not null && IsType(reader, handle, service.Namespace, service.TypeInLibraries);
        }

        // A nested type has no namespace of its own.
        var scope = reader.GetTypeReference(handle).ResolutionScope;
        return IsType(reader, handle, "", service.Name)
            && scope.Kind == HandleKind.TypeReference
            && IsType(reader, (TypeReferenceHandle)scope, service.Namespace, Service.Permissions);
    }

    private static bool IsType(MetadataReader reader, TypeReferenceHandle handle, string @namespace, string name)
    {
        var type = reader.GetTypeReference(handle);
        return reader.StringComparer.Equals(type.Name, name) && reader.StringComparer.Equals(type.Namespace, @namespace);
    }

    // Any one of the permissions is enough. Without permissions, the service needs no declaration on Wear OS.
    private sealed class Service(string @namespace, string name, string item, string appleKey, params string[] permissions)
    {
        public const string Permissions = "Permissions";

        public string Namespace { get; } = @namespace;

        public string Name { get; } = name;

        public string Item { get; } = item;

        // A type in Permissions, which IPermissions asks for.
        public bool IsPermission { get; init; }

        // The type whose property or method this is, instead of a type.
        public string? MemberOf { get; init; }

        // The type that a built library refers to when it uses this. Null when nothing there tells.
        public string? TypeInLibraries { get => field ?? (MemberOf is null ? Name : null); init; }

        public string? ContainingType => IsPermission ? Permissions : MemberOf;

        // What Watchious's own packages implement.
        public string Interface { get => field ?? (IsPermission ? "IPermissions" : MemberOf ?? Name); init; }

        public string DisplayName => ContainingType is null ? Name : $"{ContainingType}.{Name}";

        public bool IsMissing(string platform, HashSet<string> declarations)
        {
            return platform == "watchOS"
                ? !declarations.Contains(appleKey)
                : permissions.Length > 0 && !permissions.Any(declarations.Contains);
        }
    }
}
