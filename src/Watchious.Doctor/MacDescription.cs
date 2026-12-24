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

/// <param name="Expires">When it expires, as plutil prints a date.</param>
/// <param name="ApplicationIdentifier">The bundle identifier it is for, which can end with a *.</param>
public sealed record ProvisioningProfile(string Uuid, DateTimeOffset Expires, string ApplicationIdentifier, string Name)
{
    public static ProvisioningProfile? Parse(string line)
    {
        var parts = line.Split('|', 5);
        var isDate = DateTimeOffset.TryParse(parts.ElementAtOrDefault(1), out var expires);
        if (parts.Length < 5 || !isDate)
        {
            return null;
        }

        var prefix = $"{parts[3]}.";
        var identifier = parts[2].StartsWith(prefix, StringComparison.Ordinal) ? parts[2][prefix.Length..] : parts[2];
        return new ProvisioningProfile(parts[0], expires, identifier, parts[4]);
    }

    public bool IsFor(string bundleIdentifier)
    {
        return ApplicationIdentifier.EndsWith('*')
            ? bundleIdentifier.StartsWith(ApplicationIdentifier.TrimEnd('*'), StringComparison.Ordinal)
            : ApplicationIdentifier == bundleIdentifier;
    }
}
