namespace Watchious.Doctor.AppIntents;

/// <summary>A WatchiousAppIntent item of the project. One with a language has only its texts.</summary>
public sealed record AppIntentItem(string Id)
{
    public string? Language { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    /// <summary>What the user says to Siri, with {app} in the place of the app's name.</summary>
    public IReadOnlyList<string> Phrases { get; init; } = [];

    public string? Icon { get; init; }

    public string? AppleSymbol { get; init; }

    public string? OpensApp { get; init; }

    /// <summary>What it is for the Action button of an Apple Watch Ultra (ActionButtonFiles.cs).</summary>
    public string? ActionButton { get; init; }

    internal static AppIntentItem Read(string line)
    {
        var fields = line.Split('\t');
        return new AppIntentItem(fields[0])
        {
            Language = Field(1),
            Title = Field(2),
            Description = Field(3),
            Phrases = Field(4)?.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [],
            Icon = Field(5),
            AppleSymbol = Field(6),
            OpensApp = Field(7),
            ActionButton = Field(8),
        };

        string? Field(int index)
        {
            return index < fields.Length && !string.IsNullOrWhiteSpace(fields[index]) ? fields[index].Trim() : null;
        }
    }
}
