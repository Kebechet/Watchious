namespace Watchious.Doctor.Glance;

/// <summary>
/// A WatchiousControlWidget item of the project, which opens a page (Route), runs an app intent (AppIntent) or is a toggle. One with a
/// language has only its texts.
/// </summary>
public sealed record ControlItem(string Id)
{
    public string? Language { get; init; }

    public string? Title { get; init; }

    public string? Description { get; init; }

    public string? Icon { get; init; }

    public string? AppleSymbol { get; init; }

    /// <summary>What a toggle that is off shows. Without them, the same as one that is on.</summary>
    public string? OffIcon { get; init; }

    public string? OffAppleSymbol { get; init; }

    public string? Route { get; init; }

    public string? AppIntent { get; init; }

    public string? IsToggle { get; init; }

    internal bool IsOnOrOff => bool.TryParse(IsToggle, out var isToggle) && isToggle;

    internal static ControlItem Read(string line)
    {
        var fields = line.Split('\t');
        return new ControlItem(fields[0])
        {
            Language = Field(1),
            Title = Field(2),
            Description = Field(3),
            Icon = Field(4),
            AppleSymbol = Field(5),
            OffIcon = Field(6),
            OffAppleSymbol = Field(7),
            Route = Field(8),
            AppIntent = Field(9),
            IsToggle = Field(10),
        };

        string? Field(int index)
        {
            return index < fields.Length && !string.IsNullOrWhiteSpace(fields[index]) ? fields[index].Trim() : null;
        }
    }
}
