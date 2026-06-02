using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.TestHost;

namespace ParallelChatServer.IntegrationTests.Support;

internal sealed class WebSocketTestClient : IAsyncDisposable
{
    private WebSocket? _socket;
    private readonly ChatWebApplicationFactory _factory;
    private readonly Uri _uri;
    private readonly TimeSpan _timeout;

    public WebSocketTestClient(
        ChatWebApplicationFactory factory,
        string accessToken,
        TimeSpan? timeout = null)
    {
        _factory = factory;
        _timeout = timeout ?? TimeSpan.FromSeconds(10);
        _uri = new Uri(
            $"ws://localhost/ws?access_token={Uri.EscapeDataString(accessToken)}");
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        var client = _factory.Server.CreateWebSocketClient();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);
        _socket = await client.ConnectAsync(_uri, cts.Token);
    }

    public async Task SendActionAsync(
        string action,
        object payload,
        string? requestId = null,
        CancellationToken cancellationToken = default)
    {
        var envelope = new
        {
            v = 2,
            action,
            requestId,
            payload,
        };
        var json = JsonSerializer.Serialize(envelope);
        await SendTextAsync(json, cancellationToken);
    }

    public async Task<WsEnvelope> SendActionAndWaitForAsync(
        string action,
        object payload,
        Func<WsEnvelope, bool> predicate,
        string? requestId = null,
        CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);

        var receiveTask = Task.Run(
            () => WaitForAsync(predicate, cts.Token),
            CancellationToken.None);

        await SendActionAsync(action, payload, requestId, cts.Token);
        return await receiveTask;
    }

    public async Task SendTextAsync(string text, CancellationToken cancellationToken = default)
    {
        var socket = RequireSocket();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);
        var bytes = Encoding.UTF8.GetBytes(text);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, cts.Token);
    }

    public async Task<WsEnvelope> ReceiveAsync(CancellationToken cancellationToken = default)
    {
        var json = await ReceiveTextAsync(cancellationToken);
        return WsEnvelope.Parse(json);
    }

    public async Task<WsEnvelope> WaitForAsync(
        Func<WsEnvelope, bool> predicate,
        CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);

        while (!cts.IsCancellationRequested)
        {
            var envelope = await ReceiveAsync(cts.Token);
            if (predicate(envelope))
                return envelope;
        }

        throw new TimeoutException("Timed out waiting for expected WebSocket frame.");
    }

    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        if (_socket is null)
            return;

        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            cts.CancelAfter(_timeout);
            await _socket.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "test",
                cts.Token);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_socket is null)
            return;

        if (_socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
        {
            try
            {
                await _socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "dispose",
                    CancellationToken.None);
            }
            catch
            {
                // ignore
            }
        }

        _socket.Dispose();
        _socket = null;
    }

    private WebSocket RequireSocket() =>
        _socket ?? throw new InvalidOperationException("WebSocket is not connected.");

    private async Task<string> ReceiveTextAsync(CancellationToken cancellationToken)
    {
        var socket = RequireSocket();
        var buffer = new byte[64 * 1024];
        using var ms = new MemoryStream();

        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken);

            if (result.MessageType == WebSocketMessageType.Close)
                throw new WebSocketException(WebSocketError.ConnectionClosedPrematurely);

            if (result.Count > 0)
                ms.Write(buffer, 0, result.Count);

            if (result.EndOfMessage)
                break;
        }

        var json = Encoding.UTF8.GetString(ms.ToArray());
        if (string.IsNullOrWhiteSpace(json))
            throw new InvalidOperationException("Received empty WebSocket text frame.");

        return json;
    }

    public async Task<WsEnvelope> WaitForMessageAsync(
        Func<WsEnvelope, bool> predicate,
        CancellationToken cancellationToken = default)
    {
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        cts.CancelAfter(_timeout);

        while (!cts.IsCancellationRequested)
        {
            var envelope = await ReceiveAsync(cts.Token);
            if (envelope.Type == "message" && predicate(envelope))
                return envelope;
        }

        throw new TimeoutException("Timed out waiting for chat message frame.");
    }
}
