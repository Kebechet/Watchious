namespace Watchious.Samples.Counter;

public sealed record Trip(string Name, string Time, string Distance, string? Picture = null)
{
    public static readonly IReadOnlyList<Trip> All =
    [
        new("Morning run", "7:30", "5 km"),
        new("Lake", "Sunday", "8 km", Picture: "lake"),
        new("Along the river", "Saturday", "21 km"),
    ];
}
