namespace Watchious.Samples.Counter;

// Goals per day by name, as a stand-in for a database: the pages that show them don't hear about a change.
public sealed class Goals
{
    private readonly Dictionary<string, int> _values = new() { ["Steps"] = 8000, ["Minutes"] = 30, ["Floors"] = 10 };

    public async Task<IReadOnlyList<(string Name, int Value)>> LoadAsync()
    {
        await Task.Yield();
        return [.. _values.Select(goal => (goal.Key, goal.Value))];
    }

    public int Load(string name)
    {
        return _values.GetValueOrDefault(name);
    }

    public void Save(string name, int value)
    {
        _values[name] = value;
    }
}
