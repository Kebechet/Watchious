namespace Watchious.Core.Tests.Pages;

public sealed record Walk(int Number, string Name, bool IsHidden = false);

public sealed class HistoryState
{
    public List<Walk> Walks { get; set; } = [];

    public Func<Walk, object>? Key { get; set; }

    public int LoadCount { get; private set; }

    public Func<Task> OnLoadMore { get; set; } = () => Task.CompletedTask;

    public static Walk CreateWalk(int number)
    {
        return new Walk(number, $"Walk {number}");
    }

    public Task LoadMoreAsync()
    {
        LoadCount++;
        return OnLoadMore();
    }
}
