using System.Globalization;
using Android.App;
using Android.Content;
using Android.Speech;
using Microsoft.Extensions.Logging;
using Watchious.Essentials;

namespace Watchious.Hosts.WearOS.Essentials;

// The watch's own voice input, an activity whose answer WatchiousActivity.OnActivityResult passes on. An activity of the app that Android
// has created anew behind it gets the answer too, so a question outlives the one that asked.
internal sealed class WearOSSpeechToText : ISpeechToText, IDisposable
{
    // Below the codes of the Compose host's text input and of WearOSPermissions. Each question has its own, as the end of one that was
    // cancelled can arrive after the next question began.
    private const int FirstRequestCode = 0x7200;
    private const int RequestCodes = 0xF0;

    private readonly SemaphoreSlim _oneAtATime = new(1, 1);
    private readonly WearOSScreen _screen;
    private readonly ILogger _logger;
    private readonly Lock _lock = new();
    private TaskCompletionSource<string?>? _answer;
    private Activity? _asker;
    private int _requestCode = FirstRequestCode;

    public WearOSSpeechToText(WearOSScreen screen, ILogger<WearOSSpeechToText> logger)
    {
        _screen = screen;
        _logger = logger;
        screen.ActivityChanged += OnActivityChanged;
    }

    public void Dispose()
    {
        _screen.ActivityChanged -= OnActivityChanged;
    }

    public async Task<string?> ListenAsync(
        string? prompt = null,
        CultureInfo? culture = null,
        IReadOnlyList<string>? suggestions = null,
        CancellationToken cancellationToken = default)
    {
        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            var (answer, requestCode) = Start(CreateIntent(prompt, culture));
            using var cancelling = cancellationToken.Register(() => Cancel(requestCode, cancellationToken));
            return await answer;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    // Whether the result was the answer to a question.
    public bool OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
        var answer = TakeAnswer(requestCode);
        if (answer is null)
        {
            return false;
        }

        // RecognizerIntent.RESULT_NO_MATCH and the others above it. The watch's screen has told the user already.
        if (resultCode >= Result.FirstUser)
        {
            _logger.LogWarning("The watch's voice input ended with the error {Code} of RecognizerIntent.", (int)resultCode);
        }

        var text = data?.GetStringArrayListExtra(RecognizerIntent.ExtraResults)?.FirstOrDefault();
        answer.TrySetResult(string.IsNullOrEmpty(text) ? null : text);
        return true;
    }

    private static Intent CreateIntent(string? prompt, CultureInfo? culture)
    {
        var intent = new Intent(RecognizerIntent.ActionRecognizeSpeech);
        intent.PutExtra(RecognizerIntent.ExtraLanguageModel, RecognizerIntent.LanguageModelFreeForm);
        if (prompt is not null)
        {
            intent.PutExtra(RecognizerIntent.ExtraPrompt, prompt);
        }

        if (culture is not null)
        {
            intent.PutExtra(RecognizerIntent.ExtraLanguage, culture.Name);
        }

        return intent;
    }

    private (Task<string?> Answer, int RequestCode) Start(Intent intent)
    {
        var activity = _screen.Activity
            ?? throw new InvalidOperationException("The watch asks for spoken words on the app's screen, which isn't open.");
        var answer = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        int requestCode;
        lock (_lock)
        {
            _requestCode = FirstRequestCode + ((_requestCode - FirstRequestCode + 1) % RequestCodes);
            requestCode = _requestCode;
            _answer = answer;
            _asker = activity;
        }

        activity.RunOnUiThread(() =>
        {
            // It can have been cancelled meanwhile.
            if (answer.Task.IsCompleted)
            {
                return;
            }

            try
            {
                activity.StartActivityForResult(intent, requestCode);
            }
            catch (ActivityNotFoundException exception)
            {
                TakeAnswer(requestCode)?.TrySetException(new FeatureNotSupportedException($"This watch has no voice input: {exception.Message}"));
            }
        });
        return (answer.Task, requestCode);
    }

    private void Cancel(int requestCode, CancellationToken cancellationToken)
    {
        TakeAnswer(requestCode)?.TrySetCanceled(cancellationToken);
        var activity = _screen.Activity;
        activity?.RunOnUiThread(() => activity.FinishActivity(requestCode));
    }

    // Nobody answers any more when the user has closed the app itself.
    private void OnActivityChanged(Activity? activity)
    {
        TaskCompletionSource<string?>? unanswered = null;
        lock (_lock)
        {
            if (_asker is null)
            {
                return;
            }

            if (activity is not null)
            {
                _asker = activity;
            }
            else if (_asker.IsFinishing)
            {
                (unanswered, _answer, _asker) = (_answer, null, null);
            }
        }

        unanswered?.TrySetResult(null);
    }

    private TaskCompletionSource<string?>? TakeAnswer(int requestCode)
    {
        lock (_lock)
        {
            if (requestCode != _requestCode)
            {
                return null;
            }

            var answer = _answer;
            (_answer, _asker) = (null, null);
            return answer;
        }
    }
}
