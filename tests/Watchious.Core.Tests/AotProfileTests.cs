using System.Reflection;
using System.Text;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// src/Watchious.Sdk/build/Watchious.aotprofile, recorded by .github/scripts/record-aot-profile.py. Its format:
// https://github.com/dotnet/runtime/blob/release/10.0/src/mono/mono/profiler/aot.h
public class AotProfileTests
{
    private static readonly string _profile = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "build", "Watchious.aotprofile");

    [Fact]
    public void Profile_HasWhatEveryAppNeeds_AndNothingOfTheSample()
    {
        // Act
        var assemblies = ReadTypes().Select(type => type.Assembly).ToHashSet();

        // Assert
        assemblies.ShouldContain("Microsoft.AspNetCore.Components");
        assemblies.ShouldContain("Watchious.Core");
        assemblies.ShouldContain("Watchious.Controls");
        assemblies.ShouldContain("Watchious.Hosts.WearOS");
        assemblies.ShouldNotContain(assembly => assembly.StartsWith("Watchious.Samples", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Watchious.Core")]
    [InlineData("Watchious.Controls")]
    [InlineData("Watchious.Essentials")]
    public void Profile_StillKnowsTheTypesOf(string assembly)
    {
        // Arrange: without the types that the compiler makes, whose numbers change with every method before them.
        var names = ReadTypes().Where(type => type.Assembly == assembly && !type.Name.Contains('<')).Select(type => type.Name).Distinct().ToList();
        var code = Assembly.Load(assembly);

        // Act
        var missing = names.Where(name => code.GetType(name.Replace('/', '+')) is null).ToList();

        // Assert
        names.ShouldNotBeEmpty();
        ((double)missing.Count / names.Count).ShouldBeLessThan(
            0.1,
            $"{missing.Count} of {names.Count} types aren't in {assembly} any more, so the watch compiles their successors at every start. "
            + $"Record the profile again: .github/scripts/record-aot-profile.py. Missing: {string.Join(", ", missing.Take(10))}");
    }

    private static List<(string Assembly, string Name)> ReadTypes()
    {
        const byte End = 0, Image = 1, Type = 2, Generic = 3, Method = 4;

        using var reader = new BinaryReader(File.OpenRead(_profile));
        Encoding.ASCII.GetString(reader.ReadBytes(10)).ShouldBe("AOTPROFILE");
        reader.ReadInt32().ShouldBe(0x00010000);

        var images = new Dictionary<int, string>();
        var types = new List<(string Assembly, string Name)>();
        for (var kind = reader.ReadByte(); kind != End; kind = reader.ReadByte())
        {
            var id = reader.ReadInt32();
            switch (kind)
            {
                case Image:
                    images[id] = ReadString(reader);
                    ReadString(reader);
                    break;
                case Type:
                    reader.ReadByte();
                    var image = reader.ReadInt32();
                    reader.ReadInt32();
                    types.Add((images[image], ReadString(reader)));
                    break;
                case Generic:
                    reader.ReadBytes(4 * reader.ReadInt32());
                    break;
                case Method:
                    reader.ReadBytes(12);
                    ReadString(reader);
                    ReadString(reader);
                    break;
                default:
                    throw new InvalidDataException($"A record of the unknown type {kind}.");
            }
        }

        return types;
    }

    private static string ReadString(BinaryReader reader)
    {
        return Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadInt32()));
    }
}
