namespace Watchious.Benchmarks;

// The bytes that a list's changes send to the host.
internal static class PatchSizes
{
    private static readonly (string Name, Action<List<RowItem>> Change)[] _changes =
    [
        ("Change one text", rows => rows[^1].Text = "Run"),
        ("Add a row at the end", rows => rows.Add(new RowItem("Run"))),
        ("Add a row at the top", rows => rows.Insert(0, new RowItem("Run"))),
        ("Remove the first row", rows => rows.RemoveAt(0)),
        ("Move the last row to the top", rows => Move(rows, from: rows.Count - 1, to: 0)),
        ("Move the first row to the end", rows => Move(rows, from: 0, to: rows.Count - 1)),
        ("Reverse the rows", rows => rows.Reverse()),
        ("Remove all rows", rows => rows.Clear()),
    ];

    public static async Task PrintAsync(TextWriter output, params int[] rowCounts)
    {
        await output.WriteLineAsync($"| Bytes to the host | {string.Join(" | ", rowCounts.Select(count => $"{count} rows"))} |");
        await output.WriteLineAsync($"| --- |{string.Concat(rowCounts.Select(_ => " ---: |"))}");
        await PrintRowAsync("First render", _ => { });
        foreach (var (name, change) in _changes)
        {
            await PrintRowAsync(name, change);
        }

        async Task PrintRowAsync(string name, Action<List<RowItem>> change)
        {
            var sizes = new List<int>();
            foreach (var count in rowCounts)
            {
                await using var app = new RowsApp(count);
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
