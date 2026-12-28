using System.Text;
using Jint;
using Jint.Native;
using Shouldly;

namespace Watchious.Core.Tests;

// The preview page's own scripts (Watchious.Preview's preview.js, and what it needs) with a stand-in for the browser, as a host like
// the others.
public sealed class PreviewPage : IDisposable
{
    private static readonly Dictionary<string, string> Scripts = new[] { "icons.js", "glance.js", "map.js", "preview.js" }.ToDictionary(
        name => name, name => File.ReadAllText(Path.Combine(HostCoverageTests.FindRepositoryRoot(), "src", "Watchious.Preview", "wwwroot", name)));

    private readonly Engine _engine = new();

    // The simulation is a stand-in for simulation.js, which the page has beside the watch.
    public PreviewPage(string platform, string? simulation = null)
    {
        _engine.SetValue("testPlatform", platform);
        _engine.SetValue("decodeUtf8", (byte[] bytes) => Encoding.UTF8.GetString(bytes));
        using var fakeDom = new StreamReader(typeof(PreviewPage).Assembly.GetManifestResourceStream("FakeDom.js")!);
        _engine.Execute(fakeDom.ReadToEnd());
        if (simulation is not null)
        {
            _engine.Execute($"window.watchiousSimulation = {simulation};");
        }

        foreach (var script in Scripts.Values)
        {
            _engine.Execute(script);
        }
    }

    // After the first batches of a golden file.
    public static PreviewPage OpenGolden(string platform, string name, int steps)
    {
        var page = new PreviewPage(platform);
        foreach (var batch in GoldenFile.Parse(GoldenFile.Read(name)).Take(steps))
        {
            page.Apply(batch.Patches).ShouldBeNull();
        }

        return page;
    }

    public string Tree => _engine.Invoke("describeTree").AsString();

    // Such as "Label.Style", of every control drawn so far.
    public string[] ReadAttributes => _engine.Invoke("readAttributeNames").AsString().Split('\n');

    public string Warnings => _engine.Evaluate("window.warnings.join('\\n')").AsString();

    // Why the page couldn't apply the batch, or null.
    public string? Apply(byte[] patches)
    {
        var failure = _engine.Invoke("applyBatch", _engine.Intrinsics.ArrayBuffer.Construct(patches));
        return failure.IsNull() ? null : failure.AsString();
    }

    // What the page's Labels show at a time, with "|" between them.
    public string LabelTexts(DateTimeOffset now, bool isAmbient = false)
    {
        _engine.SetValue("testIsAmbient", isAmbient);
        _engine.SetValue("testNow", now.ToUnixTimeMilliseconds());
        _engine.Execute("Date.now = () => testNow; appLanguage = 'en-US'; isAmbient = testIsAmbient;");
        return _engine.Evaluate("[...nodes.values()].filter((node) => node.type === 'Label').map(labelText).join('|')").AsString();
    }

    // After a test has replaced what the script takes from the browser when it starts.
    public void Reload(string script)
    {
        _engine.Execute(Scripts[script]);
    }

    // Of an expression that is a text.
    public string Evaluate(string script)
    {
        return _engine.Evaluate(script).AsString();
    }

    // A step on every control that a crown turns.
    public void TurnCrowns()
    {
        _engine.Invoke("turnCrowns");
    }

    public void Dispose()
    {
        _engine.Dispose();
    }
}
