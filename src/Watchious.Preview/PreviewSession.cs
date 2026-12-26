using System.Globalization;
using System.Net.WebSockets;
using System.Text.Json;
using Watchious.Hosting;

namespace Watchious.Preview;

// The platform look the page shows. The names keep their brands' casing, like WatchPlatform.
internal enum PreviewPlatform
{
    WearOS,
    watchOS,
}

// One page load: an AppRun whose patches go to the page as binary WebSocket messages and its errors as text,
// with the page's events and confirmations ({"applied": true} or {"failed": "..."}) coming back as small JSON messages.
internal sealed class PreviewSession(WebSocket socket, Func<WatchiousApp> createApp, PreviewWatch watch, TimeSpan? sessionDuration, string? route)
{
    public async Task RunAsync(CancellationToken cancellationToken)
    {
        AppRun run;
        try
        {
            run = AppRun.Start(createApp, watch, sessionDuration, isForPage: true);
        }
        catch (Exception exception)
        {
            await socket.SendAsync(SessionMessage.Error(exception).Bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            await socket.CloseAsync(WebSocketCloseStatus.InternalServerError, null, cancellationToken);
            throw;
        }

        await using var session = run;
        if (!string.IsNullOrEmpty(route))
        {
            session.OpenRoute(route);
        }

        var sending = SendAsync(session, cancellationToken);
        try
        {
            await PageSocket.ReceiveAllAsync(socket, session.Receive, cancellationToken);
        }
        catch (WebSocketException)
        {
            // The page went away without saying so, as a closed browser tab does.
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            session.ReportError(exception);
        }
        finally
        {
            session.Complete();
            await sending;
        }
    }

    private async Task SendAsync(AppRun session, CancellationToken cancellationToken)
    {
        try
        {
            if (AppLanguages.All.Count > 1)
            {
                await socket.SendAsync(Languages(), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }

            if (IsRightToLeft())
            {
                await socket.SendAsync("""{"isRightToLeft":true}"""u8.ToArray(), WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
            }

        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // The page went away; there is no one left to tell.
            return;
        }

        await PageSocket.SendAllAsync(socket, session.Outgoing, cancellationToken);
    }

    private CultureInfo Language => watch.Language ?? CultureInfo.CurrentUICulture;

    // For the page's choice of them, with the one the app runs in.
    private byte[] Languages()
    {
        return JsonSerializer.SerializeToUtf8Bytes(new { languages = AppLanguages.All, language = Language.Name });
    }

    // Wear OS lays out every app as the user's language runs, watchOS only one that has that language.
    private bool IsRightToLeft()
    {
        return Language.TextInfo.IsRightToLeft
            && (watch.Platform == PreviewPlatform.WearOS || AppLanguages.Find([Language.Name], AppLanguages.All) is not null);
    }
}
