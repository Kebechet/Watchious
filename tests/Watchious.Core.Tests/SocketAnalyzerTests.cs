using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;
using Shouldly;
using Watchious.SourceGenerators;
using Xunit;

namespace Watchious.Core.Tests;

// The warning for .NET's sockets, which work everywhere but on an Apple Watch.
public class SocketAnalyzerTests
{
    [Theory]
    [InlineData("var socket = new ClientWebSocket();", "ClientWebSocket")]
    [InlineData("ClientWebSocket socket = new();", "ClientWebSocket")]
    [InlineData("var client = new HttpClient(new SocketsHttpHandler());", "SocketsHttpHandler")]
    [InlineData("var client = new TcpClient(\"example.com\", 80);", "TcpClient")]
    [InlineData("var client = new UdpClient(5000);", "UdpClient")]
    public async Task SocketOnWatchOS_Warns(string statement, string type)
    {
        // Act
        var diagnostics = await AnalyzeAsync(statement, "watchos");

        // Assert
        var diagnostic = diagnostics.ShouldHaveSingleItem();
        diagnostic.Id.ShouldBe("WATCHIOUS023");
        diagnostic.GetMessage().ShouldStartWith(type + " works in the simulator but not on an Apple Watch");
    }

    [Theory]
    [InlineData("var socket = new ClientWebSocket();", "android")]
    [InlineData("var socket = new ClientWebSocket();", "")]
    [InlineData("var client = new HttpClient();", "watchos")]
    [InlineData("try { } catch (SocketException) { }", "watchos")]
    public async Task WhatWorksThere_IsFine(string statement, string platform)
    {
        // Act
        var diagnostics = await AnalyzeAsync(statement, platform);

        // Assert
        diagnostics.ShouldBeEmpty();
    }

    private static Task<ImmutableArray<Diagnostic>> AnalyzeAsync(string statement, string platform)
    {
        var source = $$"""
            using System.Net.Http;
            using System.Net.Sockets;
            using System.Net.WebSockets;
            public class Page { public void Open() { {{statement}} } }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "App",
            [CSharpSyntaxTree.ParseText(source)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        compilation.GetDiagnostics().Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error).ShouldBeEmpty();
        var options = new AnalyzerOptions([], new BuildProperties(new() { ["WatchiousTargetPlatform"] = platform }));
        return compilation
            .WithAnalyzers([new SocketAnalyzer()], options)
            .GetAnalyzerDiagnosticsAsync(TestContext.Current.CancellationToken);
    }
}
