using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;

namespace Watchious.Preview;

// Live mode's own page (live.html), in a browser on the computer: the settings of the watches, which the app's stand-ins for the
// watch APIs tell (PreviewSettings) unless the watch tells them by itself, and what a live host can't show, such as a notification.
// It belongs to all live hosts at once.
internal sealed class LivePages
{
    private readonly ConcurrentDictionary<ChannelWriter<SessionMessage>, bool> _pages = new();

    // Also those that the pages chose before a live host started.
    public PreviewSettings Settings { get; private set; } = PreviewSettings.Default;

    public void Send(byte[] json)
    {
        foreach (var page in _pages.Keys)
        {
            Send(page, json);
        }
    }

    // Told is what the watches say of themselves, which the page can't change.
    public void SendWatches(int count, IReadOnlyDictionary<string, string> told)
    {
        Send(ToJson(new { watches = count, told }));
    }

    public async Task RunAsync(WebSocket socket, LiveSessions sessions, CancellationToken cancellationToken)
    {
        var outgoing = Channel.CreateUnbounded<SessionMessage>(new UnboundedChannelOptions { SingleReader = true });
        var page = outgoing.Writer;
        Send(page, SettingsMessage());
        _pages.TryAdd(page, true);
        sessions.ShowOnPages();
        var sending = PageSocket.SendAllAsync(socket, outgoing.Reader, cancellationToken);
        try
        {
            await PageSocket.ReceiveAllAsync(socket, json => Receive(page, sessions, json), cancellationToken);
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // The page went away without saying so, or the server stops.
        }
        finally
        {
            _pages.TryRemove(page, out _);
            page.TryComplete();
            await sending;
        }
    }

    private void Receive(ChannelWriter<SessionMessage> sender, LiveSessions sessions, ReadOnlySpan<byte> json)
    {
        var message = ClientMessage.Parse(json);
        if (message?.Settings is not null)
        {
            Settings = Settings.With(message.Value.Settings);
            foreach (var page in _pages.Keys.Where(page => page != sender))
            {
                Send(page, SettingsMessage());
            }
        }

        // Not the rest, which only a live host sends.
        if (message?.Kind is ClientMessageKind.Settings or ClientMessageKind.Notification or ClientMessageKind.Phone or ClientMessageKind.HardwareButton
            or ClientMessageKind.Route)
        {
            sessions.ReceiveFromPage(message.Value);
        }
    }

    private byte[] SettingsMessage()
    {
        return ToJson(new { settings = Settings.ToValues() });
    }

    private static void Send(ChannelWriter<SessionMessage> page, byte[] json)
    {
        page.TryWrite(new SessionMessage(json, IsText: true));
    }

    private static byte[] ToJson(object message)
    {
        return JsonSerializer.SerializeToUtf8Bytes(message);
    }
}
