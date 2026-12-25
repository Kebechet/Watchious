using System.Net.WebSockets;
using System.Threading.Channels;

namespace Watchious.Preview;

// The two directions of a page's WebSocket, whose messages are small JSON texts and, for the preview, batches of patches.
internal static class PageSocket
{
    public delegate void MessageHandler(ReadOnlySpan<byte> json);

    // Until the page closes the socket, and throws WebSocketException when it went away without saying so, as a closed browser tab does.
    public static async Task ReceiveAllAsync(WebSocket socket, MessageHandler receive, CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];
        using var message = new MemoryStream();
        while (socket.State == WebSocketState.Open)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return;
            }

            message.Write(buffer, 0, result.Count);
            if (!result.EndOfMessage)
            {
                continue;
            }

            receive(message.GetBuffer().AsSpan(0, (int)message.Length));
            message.SetLength(0);
        }
    }

    // Until the channel is completed, and then closes the socket.
    public static async Task SendAllAsync(WebSocket socket, ChannelReader<SessionMessage> messages, CancellationToken cancellationToken)
    {
        try
        {
            await foreach (var message in messages.ReadAllAsync(cancellationToken))
            {
                var type = message.IsText ? WebSocketMessageType.Text : WebSocketMessageType.Binary;
                await socket.SendAsync(message.Bytes, type, endOfMessage: true, cancellationToken);
            }

            if (socket.State == WebSocketState.Open)
            {
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, null, cancellationToken);
            }
        }
        catch (Exception exception) when (exception is WebSocketException or OperationCanceledException)
        {
            // The page went away; there is no one left to tell.
        }
    }
}
