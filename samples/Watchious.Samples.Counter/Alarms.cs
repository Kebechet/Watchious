namespace Watchious.Samples.Counter;

public sealed class Alarms
{
    public IReadOnlyList<Alarm> All { get; } =
    [
        new(1, new TimeOnly(6, 45)) { IsOn = true, Days = { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday } },
        new(2, new TimeOnly(8, 30)) { Days = { DayOfWeek.Saturday, DayOfWeek.Sunday } },
    ];
}

public sealed class Alarm(int id, TimeOnly time)
{
    public int Id { get; } = id;

    public TimeOnly Time { get; set; } = time;

    public DateOnly StartsOn { get; set; } = DateOnly.FromDateTime(DateTime.Today);

    public TimeSpan Snooze { get; set; } = TimeSpan.FromMinutes(9);

    public bool IsOn { get; set; }

    public HashSet<DayOfWeek> Days { get; } = [];
}
