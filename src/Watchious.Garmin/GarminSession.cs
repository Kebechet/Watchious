using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Watchious.Hosting;

namespace Watchious.Garmin;

// The app of one watch, which runs here: the watch asks what to show, and says which row the user selected.
internal sealed class GarminSession : IWatchiousHost, IAsyncDisposable
{
    private readonly Lock _lock = new();
    private readonly GarminTree _tree = new();
    private readonly WatchiousApp _app;
    private readonly ILogger _logger;
    private readonly HashSet<string> _unsupported = [];

    private GarminScreen _screen = GarminScreen.Empty;
    // Not from 1: a watch that still shows the screens of an earlier session must not take a new one for the one it has.
    private int _version = Random.Shared.Next(1, 1_000_000_000);
    private TaskCompletionSource _changed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private uint? _openPicker;
    private bool _hasFailed;

    public GarminSession(WatchiousApp app)
    {
        _app = app;
        _logger = app.Services.GetRequiredService<ILoggerFactory>().CreateLogger<GarminSession>();
    }

    public void Start()
    {
        _ = ObserveAsync(() => _app.StartAsync(this));
    }

    public Task ApplyPatches(ReadOnlySpan<byte> patches)
    {
        lock (_lock)
        {
            _tree.Apply(patches);
            Update();
        }

        // Not once the watch has it, which may be out of reach: the rows of the last screen go by the elements' ids, not by those of
        // the event handlers.
        return Task.CompletedTask;
    }

    // The app has logged it already.
    public void ReportError(Exception exception)
    {
        lock (_lock)
        {
            _hasFailed = true;
            Update();
        }
    }

    // Completes with the screen as soon as it is another one than the watch's, or without one when it stays the same for that long.
    public async Task<(int Version, GarminScreen? Screen)> WaitForScreenAsync(int version, string? selectedId, TimeSpan holdTime, CancellationToken cancellationToken)
    {
        List<Task> ends = [Task.Delay(holdTime, cancellationToken)];
        lock (_lock)
        {
            if (selectedId is not null)
            {
                ends.Add(Select(selectedId));
            }

            if (HasNewerThan(version))
            {
                // Also after a selection, which was made on an older screen.
                return (_version, _screen);
            }

            ends.Add(_changed.Task);
        }

        await Task.WhenAny(ends);
        cancellationToken.ThrowIfCancellationRequested();
        lock (_lock)
        {
            return (_version, HasNewerThan(version) ? _screen : null);
        }
    }

    public ValueTask DisposeAsync()
    {
        return _app.DisposeAsync();
    }

    // Not while the app starts and has no page yet.
    private bool HasNewerThan(int version)
    {
        return version != _version && _screen != GarminScreen.Empty;
    }

    private Task Select(string id)
    {
        if (_hasFailed)
        {
            _hasFailed = false;
            Update();
            return Task.CompletedTask;
        }

        if (id == GarminScreenBuilder.BackId && _openPicker is not null)
        {
            _openPicker = null;
            Update();
            return Task.CompletedTask;
        }

        // Of a page that has closed meanwhile, or a button that is disabled now.
        if (!_screen.Actions.TryGetValue(id, out var action))
        {
            return Task.CompletedTask;
        }

        _openPicker = action.PickerToOpen;
        Update();
        return action.PickerToOpen is null ? ObserveAsync(() => _app.DispatchEventAsync(action.EventHandlerId, action.EventName, action.Value)) : Task.CompletedTask;
    }

    private void Update()
    {
        var screen = _hasFailed ? BuildError() : GarminScreenBuilder.Build(_tree.Root, _openPicker, LogUnsupported);
        var isSame = screen.ShowsTheSameAs(_screen);
        // Also when it looks the same, as its events may have other handlers now.
        _screen = screen;
        if (isSame)
        {
            return;
        }

        _version++;
        _changed.SetResult();
        _changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    // The words that the app has for it, as on the other watches (WatchiousTexts).
    private GarminScreen BuildError()
    {
        var stack = _tree.Root.Children.LastOrDefault();
        var dismiss = new GarminRow(stack?.Attribute("DismissText") ?? "Dismiss", Id: "dismiss");
        return new GarminScreen("error", null, true, [new GarminRow(stack?.Attribute("ErrorText") ?? "Something went wrong"), dismiss], new Dictionary<string, GarminAction>());
    }

    private void LogUnsupported(string type)
    {
        if (_unsupported.Add(type))
        {
            _logger.LogWarning("A Garmin watch doesn't show a {Type}, only its Description.", type);
        }
    }

    // Off the calling thread, which holds the lock that the app's answer needs.
    private async Task ObserveAsync(Func<Task> work)
    {
        try
        {
            await Task.Run(work);
        }
        catch (Exception exception)
        {
            _app.ReportError(exception);
        }
    }
}
