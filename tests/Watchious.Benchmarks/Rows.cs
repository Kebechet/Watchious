using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Watchious.Benchmarks;

public sealed class RowItem(string text)
{
    public string Text { get; set; } = text;
}

// What RowsPage shows.
public sealed class Rows
{
    public List<RowItem> Items { get; } = [];

    public Func<Task> Refresh { get; set; } = () => Task.CompletedTask;
}

// A page with a list on a watch that takes every patch at once, as only the C# side is measured.
public sealed class RowsApp : IWatchiousHost, IAsyncDisposable
{
    private readonly ServiceProvider _services;
    private readonly WatchiousRenderer _renderer;

    public RowsApp(int count)
    {
        Rows.Items.AddRange(Enumerable.Range(1, count).Select(number => new RowItem($"Walk {number}")));
        _services = new ServiceCollection().AddSingleton(Rows).BuildServiceProvider();
        _renderer = new WatchiousRenderer(_services, NullLoggerFactory.Instance, this) { TextElementTypes = ["Label"] };
    }

    public Rows Rows { get; } = new();

    public int LastPatchSize { get; private set; }

    public Task StartAsync() => _renderer.AddRootComponentAsync(typeof(RowsPage));

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        LastPatchSize = patches.Length;
        return Task.CompletedTask;
    }

    public void ReportError(Exception exception) => throw new InvalidOperationException("The page failed.", exception);

    public async ValueTask DisposeAsync()
    {
        await _renderer.DisposeAsync();
        await _services.DisposeAsync();
    }
}
