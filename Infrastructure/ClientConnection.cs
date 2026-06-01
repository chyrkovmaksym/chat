using System.Net.WebSockets;
using System.Text;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Infrastructure;

public sealed class ClientConnection : IAsyncDisposable
{
    private readonly SemaphoreSlim _sendLock = new(1, 1);

    public WebSocket Socket { get; }

    public ClientConnection(WebSocket socket)
    {
        Socket = socket;
    }

    public Task SendEnvelopeAsync(
        string type,
        string? requestId,
        object payload,
        CancellationToken cancellationToken = default) =>
        SendTextAsync(ServerMessageFactory.Serialize(type, requestId, payload), cancellationToken);

    public Task SendAckAsync(string? requestId, object payload, CancellationToken cancellationToken = default) =>
        SendTextAsync(ServerMessageFactory.CreateAck(requestId, payload), cancellationToken);

    public Task SendEventAsync(
        string? requestId,
        string name,
        object data,
        CancellationToken cancellationToken = default) =>
        SendTextAsync(ServerMessageFactory.CreateEvent(requestId, name, data), cancellationToken);

    public Task SendMessageAsync(object payload, CancellationToken cancellationToken = default) =>
        SendTextAsync(ServerMessageFactory.CreateMessage(payload), cancellationToken);

    public Task SendErrorAsync(
        string message,
        CancellationToken cancellationToken = default,
        string? requestId = null) =>
        SendTextAsync(ServerMessageFactory.CreateError(requestId, message), cancellationToken);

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
