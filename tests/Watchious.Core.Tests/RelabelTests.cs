using System.Buffers.Binary;
using System.Diagnostics;
using System.Text;
using Shouldly;
using Xunit;

namespace Watchious.Core.Tests;

// retag-macho.py, which turns what .NET for iOS and the app's packages have compiled for an iPhone into code for an Apple Watch.
public sealed class RelabelTests : IDisposable
{
    private const uint BuildVersion = 0x32;
    private const uint OldIPhoneVersion = 0x25;
    private const uint OldWatchVersion = 0x30;
    private const uint OtherCommand = 0x19;
    private const uint IPhone = 2;
    private const uint IPhoneSimulator = 7;
    private const uint Watch = 4;
    private const uint WatchSimulator = 9;
    private const uint Version27 = 27 << 16;
    private const uint Version27Point2 = Version27 | (2 << 8);

    private readonly string _folder = Directory.CreateTempSubdirectory("watchious-relabel-").FullName;

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Theory]
    [InlineData("watchos", IPhone, Watch)]
    [InlineData("watchossimulator", IPhoneSimulator, WatchSimulator)]
    public async Task Object_IsForTheWatch(string target, uint platform, uint expected)
    {
        // Act
        var relabelled = await RelabelAsync(target, MachO([OtherCommand, 16, 1, 2], [BuildVersion, 24, platform, 12 << 16, 13 << 16, 0]));

        // Assert
        relabelled.ShouldBe(MachO([OtherCommand, 16, 1, 2], [BuildVersion, 24, expected, Version27, Version27Point2, 0]));
    }

    [Fact]
    public async Task ObjectForAnOldIPhone_IsForTheWatch()
    {
        // Act
        var relabelled = await RelabelAsync("watchos", MachO([OldIPhoneVersion, 16, 8 << 16, 18 << 16]));

        // Assert
        relabelled.ShouldBe(MachO([OldWatchVersion, 16, Version27, Version27Point2]));
    }

    [Fact]
    public async Task Library_EveryObjectIsForTheWatch()
    {
        // Act
        var relabelled = await RelabelAsync("watchos", Library(MachO([OldIPhoneVersion, 16, 8 << 16, 18 << 16]), MachO([BuildVersion, 24, IPhone, 12 << 16, 13 << 16, 0])));

        // Assert
        relabelled.ShouldBe(Library(MachO([OldWatchVersion, 16, Version27, Version27Point2]), MachO([BuildVersion, 24, Watch, Version27, Version27Point2, 0])));
    }

    // A 64-bit object file with nothing but load commands.
    private static byte[] MachO(params uint[][] commands)
    {
        uint[] header = [0xFEEDFACF, 0x0100000C, 0, 1, (uint)commands.Length, (uint)commands.Sum(command => command.Length * 4), 0, 0];
        var bytes = new byte[(header.Length + commands.Sum(command => command.Length)) * 4];
        var position = 0;
        foreach (var number in header.Concat(commands.SelectMany(command => command)))
        {
            BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(position), number);
            position += 4;
        }

        return bytes;
    }

    private static byte[] Library(params byte[][] objects)
    {
        var library = new List<byte>("!<arch>\n"u8.ToArray());
        foreach (var bytes in objects)
        {
            library.AddRange(Encoding.ASCII.GetBytes($"{"part.o/",-16}{0,-12}{0,-6}{0,-6}{"100644",-8}{bytes.Length,-10}`\n"));
            library.AddRange(bytes);
        }

        return [.. library];
    }

    private async Task<byte[]> RelabelAsync(string target, byte[] input)
    {
        var script = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Sdk", "tools", "retag-macho.py");
        var file = Path.Combine(_folder, "input.a");
        var output = Path.Combine(_folder, "output");
        await File.WriteAllBytesAsync(file, input, TestContext.Current.CancellationToken);
        var start = new ProcessStartInfo(
            OperatingSystem.IsWindows() ? "python" : "python3",
            [script, "--target", target, "--minos", "27.0", "--sdk", "27.2", "--output-dir", output, file])
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        using var process = Process.Start(start)!;
        var error = await process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);
        process.ExitCode.ShouldBe(0, error);
        return await File.ReadAllBytesAsync(Path.Combine(output, "input.a"), TestContext.Current.CancellationToken);
    }
}
