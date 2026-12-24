using System.Runtime.CompilerServices;
using System.Text;

namespace Watchious.Core.Tests;

// The files in tests/golden: batches of patches as the renderer sent them, and the tree a host must have after each. The C#
// HostTree, Compose's UiTree.kt, SwiftUI's UiTree.swift and the preview's preview.js all apply them in their own tests.
//
//   # a comment
//   > a batch, base64
//     what is in it, one patch a line, to read a change of the file
//   | the tree after it, one node a line (UiNode.Describe)
//   ! instead of a tree: a host must refuse this batch
public static class GoldenFile
{
    public const string UpdateVariable = "WATCHIOUS_UPDATE_GOLDEN";

    public static string Folder { get; } = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "golden");

    public static IEnumerable<string> Names => Directory.GetFiles(Folder, "*.golden").Select(file => Path.GetFileNameWithoutExtension(file)).Order(StringComparer.Ordinal);

    private static bool IsUpdating => Environment.GetEnvironmentVariable(UpdateVariable) == "1";

    public static string Read(string name)
    {
        return File.ReadAllText(Path.Combine(Folder, $"{name}.golden"));
    }

    // Null when the file has exactly this text, else what differs first.
    public static string? Compare(string name, string text)
    {
        var path = Path.Combine(Folder, $"{name}.golden");
        if (IsUpdating)
        {
            File.WriteAllText(path, text);
            return null;
        }

        string[] recorded = File.Exists(path) ? File.ReadAllLines(path) : [];
        var lines = text.TrimEnd('\n').Split('\n');
        if (recorded.SequenceEqual(lines))
        {
            return null;
        }

        var line = recorded.Zip(lines).TakeWhile(pair => pair.First == pair.Second).Count();
        return $"""
            The renderer sends something else than tests/golden/{name}.golden, line {line + 1}:
              recorded: {recorded.ElementAtOrDefault(line)}
              now:      {lines.ElementAtOrDefault(line)}
            If that is what you want, check that every host can apply it, and write the file again with {UpdateVariable}=1.
            """;
    }

    public static List<GoldenBatch> Parse(string text)
    {
        var batches = new List<GoldenBatch>();
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            switch (line[0])
            {
                case '>':
                    batches.Add(new GoldenBatch(Convert.FromBase64String(line[2..]), []));
                    break;
                case '|':
                    batches[^1].Tree.Add(line[2..].TrimEnd('\r'));
                    break;
            }
        }

        return batches;
    }
}

// Without a tree when a host must refuse it.
public sealed record GoldenBatch(byte[] Patches, List<string> Tree);
