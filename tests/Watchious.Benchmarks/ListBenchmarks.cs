using BenchmarkDotNet.Attributes;

namespace Watchious.Benchmarks;

// What a list's changes cost in C#: Blazor's diff, the native tree and the patches. The hosts' part isn't in it.
[MemoryDiagnoser]
public class ListBenchmarks
{
    private RowsApp _app = null!;

    [Params(1_000, 5_000)]
    public int Rows { get; set; }

    [Params(false, true)]
    public bool IsVirtualized { get; set; }

    [GlobalSetup]
    public async Task StartAsync()
    {
        _app = new RowsApp(Rows, IsVirtualized);
        await _app.StartAsync();
    }

    [GlobalCleanup]
    public async Task StopAsync() => await _app.DisposeAsync();

    [Benchmark]
    public async Task FirstRender()
    {
        await using var app = new RowsApp(Rows, IsVirtualized);
        await app.StartAsync();
    }

    [Benchmark]
    public Task ChangeOneText()
    {
        var row = _app.Rows.Items[0];
        row.Text = row.Text == "Run" ? "Walk" : "Run";
        return _app.Rows.Refresh();
    }

    [Benchmark]
    public async Task AddAndRemoveTheLastRow()
    {
        _app.Rows.Items.Add(new RowItem("New"));
        await _app.Rows.Refresh();
        _app.Rows.Items.RemoveAt(_app.Rows.Items.Count - 1);
        await _app.Rows.Refresh();
    }

    [Benchmark]
    public async Task RemoveAndAddHalfOfTheRows()
    {
        var removed = _app.Rows.Items.GetRange(0, Rows / 2);
        _app.Rows.Items.RemoveRange(0, Rows / 2);
        await _app.Rows.Refresh();
        _app.Rows.Items.InsertRange(0, removed);
        await _app.Rows.Refresh();
    }

    [Benchmark]
    public Task ReverseTheRows()
    {
        _app.Rows.Items.Reverse();
        return _app.Rows.Refresh();
    }
}
