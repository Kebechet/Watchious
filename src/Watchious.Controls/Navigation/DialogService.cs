using Watchious.Controls;
using Watchious.Essentials;

namespace Watchious.Navigation;

internal enum DialogStyle
{
    Alert,
    ActionSheet,
    Confirmation,
}

internal enum DialogButtonRole
{
    None,
    Destructive,
    Cancel,
}

internal sealed record DialogButton(string Text, DialogButtonRole Role);

internal sealed class DialogRequest(DialogStyle style, string title, string? message, IReadOnlyList<DialogButton> buttons)
{
    // The one who asked goes on by itself, not within the event that answered.
    private readonly TaskCompletionSource<DialogButton?> _answer = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public DialogStyle Style => style;

    public string Title => title;

    public string? Message => message;

    public IReadOnlyList<DialogButton> Buttons => buttons;

    public bool HasTextField { get; init; }

    public string? Placeholder { get; init; }

    public int MaxLength { get; init; } = int.MaxValue;

    public Keyboard Keyboard { get; init; }

    public ConfirmationKind? Kind { get; init; }

    public TimeSpan? Duration { get; init; }

    public string Text { get; set; } = "";

    // Null when the user closed the dialog without a button.
    public Task<DialogButton?> Answer => _answer.Task;

    public void Complete(DialogButton? button)
    {
        _answer.TrySetResult(button);
    }
}

// The dialogs to show, which DialogView draws one after the other. As the stack of pages, they outlive the host: a dialog that is
// open when Wear OS replaces the activity shows again on the next one.
internal sealed class DialogService(WatchiousTexts texts) : IDialogService
{
    private readonly Lock _lock = new();
    private readonly List<DialogRequest> _requests = [];

    // Raised on any thread when Current is another one.
    public event Action? Changed;

    // Lets a test check that every subscriber unsubscribed when it was disposed.
    public bool HasChangedSubscribers => Changed is not null;

    public DialogRequest? Current
    {
        get
        {
            lock (_lock)
            {
                return _requests.FirstOrDefault();
            }
        }
    }

    public async Task DisplayAlertAsync(string title, string? message, string cancel)
    {
        await ShowAsync(new DialogRequest(DialogStyle.Alert, title, message, [Cancel(cancel)]));
    }

    public async Task<bool> DisplayAlertAsync(string title, string? message, string accept, string cancel, bool isDestructive = false)
    {
        var role = isDestructive ? DialogButtonRole.Destructive : DialogButtonRole.None;
        return await AskAsync(title, message, Button(accept, role), cancel, CancellationToken.None);
    }

    // Cancelling closes the alert, or takes it out of the ones that wait.
    public async Task<bool> AskAsync(string title, string? message, DialogButton accept, string cancel, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var request = new DialogRequest(DialogStyle.Alert, title, message, [accept, Cancel(cancel)]);
        var showing = ShowAsync(request);
        using var closing = cancellationToken.Register(() => Withdraw(request));
        var answer = await showing;
        cancellationToken.ThrowIfCancellationRequested();
        return answer == accept;
    }

    public async Task<string?> DisplayActionSheetAsync(string title, string? cancel, string? destructive, params string[] buttons)
    {
        var allButtons = buttons.Select(text => Button(text, DialogButtonRole.None)).ToList();
        if (destructive is not null)
        {
            allButtons.Add(Button(destructive, DialogButtonRole.Destructive));
        }

        if (cancel is not null)
        {
            allButtons.Add(Cancel(cancel));
        }

        if (allButtons.Count == 0)
        {
            throw new ArgumentException("An action sheet needs a button.", nameof(buttons));
        }

        var answer = await ShowAsync(new DialogRequest(DialogStyle.ActionSheet, title, null, allButtons));
        return answer is null ? cancel : answer.Text;
    }

    public async Task<string?> DisplayPromptAsync(
        string title,
        string? message = null,
        string? accept = null,
        string? cancel = null,
        string? placeholder = null,
        int maxLength = int.MaxValue,
        Keyboard keyboard = Keyboard.Default,
        string initialValue = "")
    {
        return await PromptAsync(title, message, accept, cancel, placeholder, maxLength, keyboard, initialValue, CancellationToken.None);
    }

    // Cancelling closes the prompt, or takes it out of the ones that wait.
    public async Task<string?> PromptAsync(
        string title,
        string? message,
        string? accept,
        string? cancel,
        string? placeholder,
        int maxLength,
        Keyboard keyboard,
        string initialValue,
        CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxLength);
        cancellationToken.ThrowIfCancellationRequested();
        var acceptButton = Button(accept ?? texts.OK, DialogButtonRole.None);
        var request = new DialogRequest(DialogStyle.Alert, title, message, [acceptButton, Cancel(cancel ?? texts.Cancel)])
        {
            HasTextField = true,
            Placeholder = placeholder,
            MaxLength = maxLength,
            Keyboard = keyboard,
            Text = initialValue,
        };
        var showing = ShowAsync(request);
        using var closing = cancellationToken.Register(() => Withdraw(request));
        var answer = await showing;
        cancellationToken.ThrowIfCancellationRequested();
        return answer == acceptButton ? request.Text : null;
    }

    public async Task DisplayConfirmationAsync(ConfirmationKind kind, string text, TimeSpan? duration = null)
    {
        if (duration is not null)
        {
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(duration.Value, TimeSpan.Zero, nameof(duration));
        }

        await ShowAsync(new DialogRequest(DialogStyle.Confirmation, text, null, []) { Kind = kind, Duration = duration });
    }

    // Only the first answer counts: a second tap can be on its way when the dialog closes.
    public void Answer(DialogRequest request, DialogButton? button)
    {
        lock (_lock)
        {
            if (_requests.FirstOrDefault() != request)
            {
                return;
            }

            _requests.RemoveAt(0);
        }

        Changed?.Invoke();
        request.Complete(button);
    }

    private void Withdraw(DialogRequest request)
    {
        lock (_lock)
        {
            if (!_requests.Remove(request))
            {
                return;
            }
        }

        Changed?.Invoke();
        request.Complete(null);
    }

    private static DialogButton Cancel(string text)
    {
        return Button(text, DialogButtonRole.Cancel);
    }

    private static DialogButton Button(string text, DialogButtonRole role)
    {
        ArgumentException.ThrowIfNullOrEmpty(text);
        return new DialogButton(text, role);
    }

    private Task<DialogButton?> ShowAsync(DialogRequest request)
    {
        ArgumentException.ThrowIfNullOrEmpty(request.Title);
        bool isShown;
        lock (_lock)
        {
            _requests.Add(request);
            isShown = _requests.Count == 1;
        }

        if (isShown)
        {
            Changed?.Invoke();
        }

        return request.Answer;
    }
}
