namespace Watchious.Core.Tests.Pages;

public sealed class SavingPageState
{
    // Runs what waits for it at once, so that a test sees the result when SetResult returns.
    public TaskCompletionSource Saved { get; } = new();

    public int SaveCount { get; set; }

    public string[] RoutesAfterSave { get; set; } = ["/detail/7"];

    public Dictionary<string, object?>? Parameters { get; set; }

    public string? RouteAfterChoice { get; set; }

    public Task Background { get; set; } = Task.CompletedTask;
}
