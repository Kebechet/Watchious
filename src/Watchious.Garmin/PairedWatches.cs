using System.Security.Cryptography;
using System.Text;

namespace Watchious.Garmin;

// The keys of the watches that the user has accepted, each a line with its hash: the file alone doesn't let anyone in.
internal sealed class PairedWatches
{
    private const int KeyLength = 32;

    private readonly string _path;
    private readonly HashSet<string> _hashes;

    public PairedWatches(string path)
    {
        _path = path;
        _hashes = File.Exists(path) ? [.. File.ReadAllLines(path)] : [];
    }

    // 16 random bytes in hexadecimal, as the watch makes them.
    public static bool IsKey(string? key)
    {
        return key?.Length == KeyLength && key.All(char.IsAsciiHexDigit);
    }

    public bool Contains(string key)
    {
        lock (_hashes)
        {
            return _hashes.Contains(HashOf(key));
        }
    }

    public void Add(string key)
    {
        lock (_hashes)
        {
            if (_hashes.Add(HashOf(key)))
            {
                File.WriteAllLines(_path, _hashes);
            }
        }
    }

    private static string HashOf(string key)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(key.ToLowerInvariant())));
    }
}
