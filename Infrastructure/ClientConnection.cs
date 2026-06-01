using System.Net.WebSockets;
using System.Text;

namespace ParallelChatServer.Infrastructure;

public sealed class ClientConnection : IAsyncDisposable
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public WebSocket Socket { get; }

    public ClientConnection(WebSocket socket)
    {
        Socket = socket;
    }

    public async Task SendTextAsync(string message, CancellationToken cancellationToken = default)
    {
        if (Socket.State != WebSocketState.Open)
            return;

        await _sendLock.WaitAsync(cancellationToken);
        try
        {
            if (Socket.State != WebSocketState.Open)
                return;

            var bytes = Encoding.UTF8.GetBytes(message);
            await Socket.SendAsync(
                new ArraySegment<byte>(bytes),
                WebSocketMessageType.Text,
                endOfMessage: true,
                cancellationToken);
        }
        finally
        {
            _sendLock.Release();
        }
    }

    public async Task SendErrorAsync(string message, CancellationToken cancellationToken = default)
    {
        var json = System.Text.Json.JsonSerializer.Serialize(new { type = "error", message });
        await SendTextAsync(json, cancellationToken);
    }

    public async Task CloseAsync(
        WebSocketCloseStatus status,
        string description,
        CancellationToken cancellationToken = default)
    {
        if (Socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            await Socket.CloseAsync(status, description, cancellationToken);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _sendLock.Dispose();

        if (Socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                await Socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Connection closed",
                    CancellationToken.None);
            }
            catch
            {
                // Ignore errors during cleanup
            }
        }

        Socket.Dispose();
    }
}
