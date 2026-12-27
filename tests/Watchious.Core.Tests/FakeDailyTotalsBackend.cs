using Watchious.Health;

namespace Watchious.Core.Tests;

internal sealed class FakeDailyTotalsBackend : IDailyTotalsBackend
{
    private Action<DailyTotalsReading>? _received;

    public List<string> Calls { get; } = [];

    public IReadOnlyCollection<DailyTotal> Supported { get; set; } = Enum.GetValues<DailyTotal>();

    public Exception? StartError { get; set; }

    // What the watch tells as soon as it starts.
    public List<DailyTotalsReading> FirstReadings { get; } = [];

    public Task<IReadOnlyCollection<DailyTotal>> GetSupportedAsync()
    {
        return Task.FromResult(Supported);
    }

    public Task<bool> RequestPermissionAsync(IReadOnlyCollection<DailyTotal> totals, CancellationToken cancellationToken)
    {
        return Task.FromResult(true);
    }

    public Task StartAsync(IReadOnlyCollection<DailyTotal> totals, Action<DailyTotalsReading> received)
    {
        Calls.Add($"start {string.Join(", ", totals)}");
        if (StartError is not null)
        {
            return Task.FromException(StartError);
        }

        _received = received;
        FirstReadings.ForEach(received);
        return Task.CompletedTask;
    }

    // A reading can still be on its way, so the fake keeps the callback.
    public Task StopAsync()
    {
        Calls.Add("stop");
        return Task.CompletedTask;
    }

    public void Send(DateOnly day, DailyTotal total, double value)
    {
        _received?.Invoke(new DailyTotalsReading(day, total, value));
    }
}
