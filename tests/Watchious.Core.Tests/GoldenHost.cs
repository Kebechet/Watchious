using System.Text;
using Watchious.Protocol;

namespace Watchious.Core.Tests;

// Writes down what the renderer sends as a golden file (see GoldenFile).
internal sealed class GoldenHost(string comment) : IWatchiousHost
{
    // An app may still draw on another thread while a test reads.
    private readonly Lock _lock = new();
    private readonly StringBuilder _text = new($"# {comment}\n");
    private readonly List<Exception> _reportedErrors = [];

    // Cuts off the end of the next batch, which no host can apply then.
    public bool IsNextBatchCut { get; set; }

    public HostTree Tree { get; } = new();

    public List<Exception> Errors
    {
        get
        {
            lock (_lock)
            {
                return [.. _reportedErrors, .. Tree.ShownErrors];
            }
        }
    }

    public string Text
    {
        get
        {
            lock (_lock)
            {
                return _text.ToString();
            }
        }
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        if (!IsNextBatchCut)
        {
            Add(patches);
            return Task.CompletedTask;
        }

        IsNextBatchCut = false;
        AddRefused("The end of the batch is missing.", patches[..^3]);
        AddRefused("A host with half a batch in its tree refuses the next one too.", patches);
        return Task.FromException(new InvalidDataException("The end of the batch is missing."));
    }

    public void ReportError(Exception exception)
    {
        lock (_lock)
        {
            _reportedErrors.Add(exception);
        }
    }

    public void Comment(string comment)
    {
        lock (_lock)
        {
            _text.Append($"\n# {comment}\n");
        }
    }

    public void Add(ReadOnlySpan<byte> patches)
    {
        var batch = Patch.ReadAll(patches);
        lock (_lock)
        {
            Tree.Apply(batch);
            AddBatch(patches);
            foreach (var patch in batch)
            {
                _text.Append($"  {UiNode.Escape(patch.ToString())}\n");
            }

            foreach (var line in Tree.Root.Describe().TrimEnd('\n').Split('\n'))
            {
                _text.Append($"| {line}\n");
            }
        }
    }

    public void AddRefused(string reason, ReadOnlySpan<byte> patches)
    {
        lock (_lock)
        {
            Comment(reason);
            AddBatch(patches);
            _text.Append("!\n");
        }
    }

    private void AddBatch(ReadOnlySpan<byte> patches)
    {
        _text.Append($"> {Convert.ToBase64String(patches)}\n");
    }
}
