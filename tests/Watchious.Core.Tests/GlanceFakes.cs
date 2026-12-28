using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shouldly;
using Watchious.Essentials;
using Watchious.Glance;
using Xunit;

namespace Watchious.Core.Tests;

// What the tests of the complications, the cards and the toggles share.
internal static class GlanceFakes
{
    public static async Task WaitUntilAsync(Func<bool> isTrue)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        while (!isTrue())
        {
            await Task.Delay(10, timeout.Token);
        }
    }

    // With a file in tests/glance, which the tests of the watches' own code read too.
    public static async Task CompareWithRecordedAsync(string fileName, string data)
    {
        var file = Path.Combine(HostCoverageTests.FindRepositoryRoot(), "tests", "glance", fileName);
        var json = JsonNode.Parse(data)!
            .ToJsonString(new JsonSerializerOptions { WriteIndented = true, NewLine = "\n", Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping }) + "\n";
        if (Environment.GetEnvironmentVariable(GoldenFile.UpdateVariable) == "1")
        {
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            await File.WriteAllTextAsync(file, json, TestContext.Current.CancellationToken);
        }

        var recorded = await File.ReadAllTextAsync(file, TestContext.Current.CancellationToken);
        json.ShouldBe(recorded.ReplaceLineEndings("\n"), $"Record it again with {GoldenFile.UpdateVariable}=1, and check that each reader knows it.");
    }
}

internal sealed class FakeGlanceSurface : IControlSurface
{
    private int _updates;

    // A tap on a toggle.
    public Func<string, bool, Task>? Set { get; private set; }

    public ConcurrentDictionary<string, string> Shown { get; } = new();

    public int Updates => _updates;

    public string? Read(string id)
    {
        return Shown.GetValueOrDefault(id);
    }

    public void Show(string id, string data)
    {
        Shown[id] = data;
        Interlocked.Increment(ref _updates);
    }

    public void Listen(Func<string, bool, Task> set)
    {
        Set = set;
    }
}

internal sealed class FakeWatchFace : ISimulatedWatchFace
{
    public ConcurrentDictionary<string, string> Complications { get; } = new();

    public ConcurrentDictionary<string, string> Cards { get; } = new();

    public ConcurrentDictionary<string, string> Toggles { get; } = new();

    // A tap on a toggle.
    public Func<string, bool, Task>? SetToggle { get; private set; }

    public void ShowComplication(string id, IReadOnlyList<string> types, string data)
    {
        Complications[id] = data;
    }

    public void ShowCard(string id, string data)
    {
        Cards[id] = data;
    }

    public void ShowToggle(string id, string data)
    {
        Toggles[id] = data;
    }

    public void ListenToToggles(Func<string, bool, Task> set)
    {
        SetToggle = set;
    }
}

// Its updates count up: "0", "1".
internal sealed class FakeInspectedGlance(string id, IReadOnlyList<string>? types) : IInspectedGlance
{
    private int _count;

    public Action<InspectedGlance>? Listener { get; set; }

    public IReadOnlyList<InspectedGlance> Read()
    {
        return [new InspectedGlance(id, types, _count.ToString(CultureInfo.InvariantCulture))];
    }

    public Task UpdateAllAsync(CancellationToken cancellationToken)
    {
        _count++;
        Listener?.Invoke(Read()[0]);
        return Task.CompletedTask;
    }
}

internal sealed class FakeGlanceAppInfo : IAppInfo
{
    public string Name => "App";

    public string PackageName => "com.example.app";

    public string VersionString => "1.0";

    public Version Version { get; } = new(1, 0);

    public string BuildString => "1";

    public void ShowSettingsUI()
    {
    }
}
