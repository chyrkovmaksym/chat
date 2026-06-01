using System.Net.WebSockets;
using System.Text;

namespace ParallelChatServer.Infrastructure;

public static class WebSocketHelpers
{
    public const int DefaultMaxMessageBytes = 65536;

    public static async Task<string?> ReceiveFullTextMessageAsync(
        WebSocket socket,
        CancellationToken cancellationToken,
        int maxBytes = DefaultMaxMessageBytes)
    {
        using var stream = new MemoryStream();
        var buffer = new byte[4096];

        while (true)
        {
            var result = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), cancellationToken);

            if (result.MessageType == WebSocketMessageType.Close)
                return null;

            if (result.MessageType != WebSocketMessageType.Text)
                continue;

            if (stream.Length + result.Count > maxBytes)
            {
                await socket.CloseAsync(
                    WebSocketCloseStatus.MessageTooBig,
                    "Message exceeds maximum size",
                    cancellationToken);
                return null;
            }

            stream.Write(buffer, 0, result.Count);

            if (result.EndOfMessage)
                break;
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
