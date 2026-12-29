using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// What the compiler says about an app that reads its preferences.
public class PreferencesTests
{
    [Theory]
    [InlineData("IPreferences")]
    [InlineData("IPageState")]
    [InlineData("StringPreferences")]
    public void TextWithADefault_IsNeverNull(string type)
    {
        // Act
        var warnings = Compile($"string Read({type} preferences) => preferences.Get(\"name\", \"\");");

        // Assert
        warnings.ShouldBeEmpty();
    }

    [Theory]
    [InlineData("IPreferences")]
    [InlineData("IPageState")]
    [InlineData("StringPreferences")]
    public void TextWithoutADefault_CanBeNull(string type)
    {
        // Act
        var warnings = Compile($"string Read({type} preferences) => preferences.Get(\"name\", null);");

        // Assert
        warnings.ShouldHaveSingleItem().Id.ShouldBe("CS8603");
    }

    [Fact]
    public void OwnPreferences_NeedNoAttribute()
    {
        // Act
        var warnings = Compile("""
            abstract class Fake : IPreferences
            {
                public string? Get(string key, string? defaultValue) => defaultValue;
                public abstract bool ContainsKey(string key);
                public abstract void Remove(string key);
                public abstract void Clear();
                public abstract bool Get(string key, bool defaultValue);
                public abstract int Get(string key, int defaultValue);
                public abstract long Get(string key, long defaultValue);
                public abstract double Get(string key, double defaultValue);
                public abstract void Set(string key, string? value);
                public abstract void Set(string key, bool value);
                public abstract void Set(string key, int value);
                public abstract void Set(string key, long value);
                public abstract void Set(string key, double value);
            }
            """);

        // Assert
        warnings.ShouldBeEmpty();
    }

    private static ImmutableArray<Diagnostic> Compile(string member)
    {
        var source = $$"""
            using Watchious.Essentials;
            using Watchious.Navigation;
            public class Page { {{member}} }
            """;
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Select(path => MetadataReference.CreateFromFile(path));
        var compilation = CSharpCompilation.Create(
            "App",
            [CSharpSyntaxTree.ParseText(source, cancellationToken: TestContext.Current.CancellationToken)],
            references,
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable));

        return [.. compilation.GetDiagnostics(TestContext.Current.CancellationToken).Where(diagnostic => diagnostic.Severity >= DiagnosticSeverity.Warning)];
    }
}
