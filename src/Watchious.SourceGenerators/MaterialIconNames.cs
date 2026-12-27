using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Watchious.SourceGenerators;

// The Material icons that the Compose host can draw, from MaterialIcons.txt. The host's MaterialIconNamesTest compares it with Compose.
internal sealed class MaterialIconNames
{
    private readonly HashSet<string> _names = [.. ReadNames()];
    private readonly Dictionary<string, string> _namesByLetters;

    public MaterialIconNames()
    {
        _namesByLetters = _names.GroupBy(LettersOf).ToDictionary(names => names.Key, names => names.First());
    }

    public bool Contains(string name)
    {
        return _names.Contains(name);
    }

    // Google's page writes directions_boat and 3d_rotation where Compose has DirectionsBoat and _3dRotation.
    public string? FindSpelling(string name)
    {
        return _namesByLetters.TryGetValue(LettersOf(name), out var spelling) ? spelling : null;
    }

    private static string LettersOf(string name)
    {
        return new string([.. name.Where(char.IsLetterOrDigit)]).ToLowerInvariant();
    }

    private static IEnumerable<string> ReadNames()
    {
        using var stream = typeof(MaterialIconNames).Assembly.GetManifestResourceStream("MaterialIcons.txt")!;
        using var reader = new StreamReader(stream);
        while (!reader.EndOfStream)
        {
            yield return reader.ReadLine()!;
        }
    }
}
