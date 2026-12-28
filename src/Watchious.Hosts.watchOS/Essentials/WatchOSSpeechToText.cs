using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Watchious.Essentials;

namespace Watchious.Hosts.watchOS.Essentials;

// The watch's own text input, where the user speaks or types.
internal sealed class WatchOSSpeechToText : ISpeechToText
{
    private const int NoPage = -1;
    private const int Answered = 1;

    // The watch shows one text input at a time.
    private readonly SemaphoreSlim _oneAtATime = new(1, 1);

    public async Task<string?> ListenAsync(
        string? prompt = null,
        CultureInfo? culture = null,
        IReadOnlyList<string>? suggestions = null,
        CancellationToken cancellationToken = default)
    {
        var answers = JsonSerializer.Serialize(suggestions ?? [], WatchOSSpeechToTextJsonContext.Default.IReadOnlyListString);
        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            var result = await WatchOSCallbacks.RunAsync(
                token => WatchOSNative.SpeechToTextListen(answers, token), WatchOSNative.SpeechToTextStop, cancellationToken);
            return result switch
            {
                NoPage => throw new InvalidOperationException("The watch asks for spoken words on the app's screen, which isn't open."),
                Answered => WatchOSNative.TakeString(WatchOSNative.SpeechToTextText()),
                _ => null,
            };
        }
        finally
        {
            _oneAtATime.Release();
        }
    }
}

[JsonSerializable(typeof(IReadOnlyList<string>))]
internal sealed partial class WatchOSSpeechToTextJsonContext : JsonSerializerContext;
