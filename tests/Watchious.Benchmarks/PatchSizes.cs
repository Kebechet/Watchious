namespace Watchious.Benchmarks;

// The bytes that a list's changes send to the host.
internal static class PatchSizes
{
    private static readonly (int Count, bool IsVirtualized)[] _lists = [(50, false), (1_000, false), (5_000, false), (1_000, true), (5_000, true)];

    private static readonly (string Name, Action<List<RowItem>> Change)[] _changes =
    [
        ("Change one text", rows => rows[0].Text = "Run"),
        ("Add a row at the end", rows => rows.Add(new RowItem("Run"))),
        ("Add a row at the top", rows => rows.Insert(0, new RowItem("Run"))),
        ("Remove the first row", rows => rows.RemoveAt(0)),
        ("Move the last row to the top", rows => Move(rows, from: rows.Count - 1, to: 0)),
        ("Move the first row to the end", rows => Move(rows, from: 0, to: rows.Count - 1)),
        ("Reverse the rows", rows => rows.Reverse()),
        ("Remove all rows", rows => rows.Clear()),
    ];

    public static async Task PrintAsync(TextWriter output)
    {
        await output.WriteLineAsync($"| Bytes to the host | {string.Join(" | ", _lists.Select(list => $"{list.Count} rows{(list.IsVirtualized ? " in a Virtualize" : "")}"))} |");
        await output.WriteLineAsync($"| --- |{string.Concat(_lists.Select(_ => " ---: |"))}");
        await PrintRowAsync("First render", _ => { });
        foreach (var (name, change) in _changes)
        {
            await PrintRowAsync(name, change);
        }

        async Task PrintRowAsync(string name, Action<List<RowItem>> change)
        {
            var sizes = new List<int>();
            foreach (var (count, isVirtualized) in _lists)
            {
                await using var app = new RowsApp(count, isVirtualized);
                await app.StartAsync();
                change(app.Rows.Items);
                await app.Rows.Refresh();
                sizes.Add(app.LastPatchSize);
            }

            await output.WriteLineAsync($"| {name} | {string.Join(" | ", sizes)} |");
        }
    }

    private static void Move(List<RowItem> rows, int from, int to)
    {
        var row = rows[from];
        rows.RemoveAt(from);
        rows.Insert(to, row);
    }
}
