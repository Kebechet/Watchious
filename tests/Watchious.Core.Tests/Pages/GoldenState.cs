namespace Watchious.Core.Tests.Pages;

// What the page of a golden file shows, step by step.
public sealed class GoldenState
{
    public string Control { get; init; } = "";

    public List<string> Items { get; set; } = [];

    public int Step { get; set; }

    // Set by the page.
    public Func<Task> RefreshAsync { get; set; } = () => throw new InvalidOperationException("No page shows this state.");
}
