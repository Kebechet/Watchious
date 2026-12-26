using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warning for iPhone APIs in an app for the Apple Watch, which .NET for iOS's bindings let the compiler accept.
public class MissingOnWatchOSAnalyzerTests
{
    // As in .NET for iOS, of which this computer needn't have a copy.
    private const string Bindings = """
        using System;
        using Foundation;
        namespace Foundation
        {
            public sealed class ExportAttribute(string selector) : Attribute { public string Selector { get; } = selector; }
        }
        namespace CoreHaptics
        {
            public class CHHapticEngine { public CHHapticEngine() { } public void Start() { } }
            public enum CHHapticEngineStoppedReason { SystemError }
        }
        namespace AudioToolbox
        {
            public class SystemSound { public static readonly SystemSound Vibrate = new(); public const int Limit = 30; }
        }
        namespace UIKit
        {
            public class UIViewController { }
            public class UIDevice { public static UIDevice CurrentDevice => null; }
            public class UIColor { public static UIColor Red => null; }
        }
        namespace CoreLocation
        {
            public class CLLocationManager
            {
                [Export("startUpdatingLocation")] public virtual void StartUpdatingLocation() { }
                [Export("startMonitoringSignificantLocationChanges")] public virtual void StartMonitoringSignificantLocationChanges() { }
                [Export("locationServicesEnabled")] public static bool LocationServicesEnabled => true;
                public static bool IsMonitoringAvailable(Type type) => false;
                public bool PausesLocationUpdatesAutomatically
                {
                    [Export("pausesLocationUpdatesAutomatically")] get => true;
                    [Export("setPausesLocationUpdatesAutomatically:")] set { }
                }
            }
        }
        """;

    [Theory]
    [InlineData("new CoreHaptics.CHHapticEngine().Start();", "CoreHaptics.CHHapticEngine")]
    [InlineData("var device = UIKit.UIDevice.CurrentDevice;", "UIKit.UIDevice")]
    [InlineData("new CLLocationManager().StartMonitoringSignificantLocationChanges();", "CLLocationManager.StartMonitoringSignificantLocationChanges")]
    [InlineData("Action start = new CLLocationManager().StartMonitoringSignificantLocationChanges;", "CLLocationManager.StartMonitoringSignificantLocationChanges")]
    [InlineData("new CLLocationManager().PausesLocationUpdatesAutomatically = false;", "CLLocationManager.PausesLocationUpdatesAutomatically")]
    [InlineData("CLLocationManager.IsMonitoringAvailable(typeof(object));", "CLLocationManager.IsMonitoringAvailable")]
    [InlineData("var sound = AudioToolbox.SystemSound.Vibrate;", "AudioToolbox.SystemSound")]
    public async Task IPhoneApi_OnWatchOS_Warns(string statement, string name)
    {
        // Act
        var diagnostics = await AnalyzeAsync(InPage(statement), "watchos");

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS035");
        diagnostic.GetMessage().ShouldStartWith(name + " is an API of the iPhone that Apple doesn't offer on watchOS");
    }

    [Fact]
    public async Task ClassOfTheIPhoneAsABaseClass_Warns()
    {
        // Act
        var diagnostics = await AnalyzeAsync("public class Screen : UIKit.UIViewController { }", "watchos");

        // Assert
        diagnostics.ShouldHaveSingleItem().GetMessage().ShouldStartWith("UIKit.UIViewController is an API of the iPhone");
    }

    [Theory]
    [InlineData("new CoreHaptics.CHHapticEngine();", "")]
    [InlineData("new CLLocationManager().StartUpdatingLocation();", "watchos")]
    [InlineData("var isEnabled = CLLocationManager.LocationServicesEnabled;", "watchos")]
    [InlineData("var color = UIKit.UIColor.Red;", "watchos")]
    [InlineData("var reason = CoreHaptics.CHHapticEngineStoppedReason.SystemError;", "watchos")]
    [InlineData("var limit = AudioToolbox.SystemSound.Limit;", "watchos")]
    [InlineData("new Photos.Album();", "watchos")]
    public async Task WhatWorksThere_IsFine(string statement, string platform)
    {
        // Act
        var diagnostics = await AnalyzeAsync(InPage(statement), platform);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    // With an own namespace that is called like one of the iPhone's frameworks.
    private static string InPage(string statement)
    {
        return $$"""
            using System;
            using CoreLocation;
            namespace Photos { public class Album { } }
            public class Page { public void Open() { {{statement}} } }
            """;
    }

    private static async Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string source, string platform)
    {
        var framework = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
            .ToList();
        var bindings = Compile("Microsoft.iOS", Bindings, framework);
        var app = Compile("App", source, [.. framework, bindings.ToMetadataReference()]);
        var options = new AnalyzerOptions([], new BuildProperties(new() { ["WatchiousTargetPlatform"] = platform }));
        return await app
            .WithAnalyzers([new MissingOnWatchOSAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }

    private static CSharpCompilation Compile(string name, string source, IEnumerable<MetadataReference> references)
    {
        var compilation = CSharpCompilation.Create(
            name,
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        return compilation;
    }
}
