using System.Globalization;
using Watchious.Messaging;
using Watchious.Push;

namespace Watchious.Samples.Counter;

// A break that the phone sample ("Break on the watch") or a push with only data starts: {"break": "2026-12-27T15:30:00Z"}. The watch
// runs this also while the app is closed. It is the end and not a length, as it may arrive later. Anything else ends the break.
public sealed class BreakFromAfar(Breaks breaks) : IPhoneMessageHandler, IPushHandler
{
    private const string EndKey = "break";

    public Task OnUserInfoReceivedAsync(IReadOnlyDictionary<string, string> userInfo, CancellationToken cancellationToken)
    {
        return TakeAsync(userInfo);
    }

    public Task OnReceivedAsync(PushMessage message, CancellationToken cancellationToken)
    {
        return TakeAsync(message.Data);
    }

    private async Task TakeAsync(IReadOnlyDictionary<string, string> values)
    {
        if (!values.TryGetValue(EndKey, out var text))
        {
            return;
        }

        var isTime = DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var end);
        await breaks.SetEndAsync(isTime ? end : null);
    }
}
