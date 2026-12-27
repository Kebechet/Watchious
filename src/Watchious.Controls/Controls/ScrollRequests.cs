namespace Watchious.Controls;

// The place that C# wants a List or ScrollView to scroll to. It is an attribute until the watch has answered that it is there, so
// that a watch which gets all of the page again doesn't scroll once more.
internal sealed class ScrollRequests
{
    // The watch's answers: that a List or ScrollView is where it was to scroll to, or that a control in one is on the screen.
    public static readonly string[] AnswerEventNames = ["scrolledto", "scrolledintoview"];

    // Of every control that isn't on the page any more.
    public static readonly ScrollRequests Gone = new();

    private int _lastId;
    private string? _place;
    private TaskCompletionSource? _completion;

    public bool IsWaiting => _completion is not null;

    // The one before is over then, wherever it got to.
    public Task StartAsync(string place, bool isAnimated)
    {
        if (this == Gone)
        {
            return Task.FromCanceled(new CancellationToken(canceled: true));
        }

        _completion?.TrySetResult();
        _completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _place = $"{ProtocolValue.Of(isAnimated)} {place}";
        _lastId++;
        return _completion.Task;
    }

    // "3 true Row 12 Center": its number, whether the way there is animated, and the place.
    public string? ToProtocol()
    {
        return IsWaiting ? $"{ProtocolValue.Of(_lastId)} {_place}" : null;
    }

    public void OnAnswer(string? id)
    {
        if (id == ProtocolValue.Of(_lastId))
        {
            _completion?.TrySetResult();
            _completion = null;
        }
    }

    // What waits for it ends there, as it would work on a page that nobody sees.
    public void Leave()
    {
        _completion?.TrySetCanceled();
        _completion = null;
    }
}
