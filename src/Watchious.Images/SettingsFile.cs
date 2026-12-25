namespace Watchious.Tools;

/// <summary>The key=value lines in which a target of the SDK gives a tool its settings.</summary>
internal sealed class SettingsFile
{
    private readonly List<KeyValuePair<string, string>> _values = [];

    public static SettingsFile Read(string path)
    {
        var file = new SettingsFile();
        foreach (var line in File.ReadAllLines(path))
        {
            var separator = line.IndexOf('=');
            if (separator > 0)
            {
                file._values.Add(new(line[..separator].Trim(), line[(separator + 1)..].Trim()));
            }
        }

        return file;
    }

    public string? Get(string key)
    {
        return GetAll(key).LastOrDefault();
    }

    /// <summary>For a key with a line for each value.</summary>
    public IEnumerable<string> GetAll(string key)
    {
        return _values.Where(line => line.Key == key && !string.IsNullOrWhiteSpace(line.Value)).Select(line => line.Value);
    }
}
