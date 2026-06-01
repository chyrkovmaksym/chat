using System.Net.WebSockets;
using Microsoft.Extensions.Options;
using ParallelChatServer.Configuration;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Messaging;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.WebSockets;

public sealed class WebSocketSessionLoop(
    IOptions<ChatOptions> options,
    IChatService chatService,
    MessageDispatcher dispatcher,
    ILogger<WebSocketSessionLoop> logger)
{
    public async Task RunAsync(
        ClientConnection connection,
        ClientSession session,
        CancellationToken cancellationToken)
    {
        var maxBytes = options.Value.MaxMessageBytes;

        try
        {
            while (connection.Socket.State == WebSocketState.Open)
            {
                var messageString = await WebSocketHelpers.ReceiveFullTextMessageAsync(
                    connection.Socket,
                    cancellationToken,
                    maxBytes);

                if (messageString is null)
                    break;

                if (!ClientEnvelope.TryParse(messageString, out var envelope, out var parseError))
                {
                    logger.LogWarning("Invalid client envelope: {Error}", parseError);
                    await connection.SendErrorAsync(
                        parseError ?? "Invalid request",
                        cancellationToken);
                    continue;
                }

                logger.LogDebug(
                    "Dispatching action {Action} requestId={RequestId}",
                    envelope!.Action,
                    envelope.RequestId);

                var context = new MessageContext
                {
                    Connection = connection,
                    Session = session,
                    RequestId = envelope.RequestId,
                    Payload = envelope.Payload,
                    CancellationToken = cancellationToken
                };

                await dispatcher.DispatchAsync(envelope.Action, context);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (WebSocketException ex)
        {
            logger.LogWarning(ex, "WebSocket error");
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Unhandled session error");
        }
        finally
        {
            if (session.Username is not null)
            {
                await chatService.DisconnectUserAsync(
                    session.Username,
                    session.UserId,
                    connection,
                    CancellationToken.None);
            }
        }
    }
}
