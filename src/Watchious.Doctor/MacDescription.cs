namespace Watchious.Doctor;

/// <summary>What describe-mac.sh printed.</summary>
public sealed class MacDescription
{
    private readonly ILookup<string, string> _values;

    private MacDescription(ILookup<string, string> values)
    {
        _values = values;
    }

    public static MacDescription Parse(string output)
    {
        var values = output.Split('\n')
            .Select(line => line.TrimEnd('\r').Split('=', 2))
            .Where(parts => parts.Length == 2 && parts[1].Trim().Length > 0)
            .ToLookup(parts => parts[0], parts => parts[1].Trim());
        return new MacDescription(values);
    }

    /// <summary>False when the script ended before its last line.</summary>
    public bool IsComplete => _values.Contains("done");

    public string? Get(string key)
    {
        return _values[key].FirstOrDefault();
    }

    public IReadOnlyList<string> GetAll(string key)
    {
        return [.. _values[key]];
    }
}
