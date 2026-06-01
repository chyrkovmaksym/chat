using System.Net.WebSockets;
using System.Text.Json;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Messaging;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.WebSockets;

public sealed class WebSocketSessionLoop(
    IChatService chatService,
    MessageDispatcher dispatcher)
{
    public async Task RunAsync(ClientConnection connection, CancellationToken cancellationToken)
    {
        var session = new ClientSession();

        try
        {
            while (connection.Socket.State == WebSocketState.Open)
            {
                var messageString = await WebSocketHelpers.ReceiveFullTextMessageAsync(
                    connection.Socket,
                    cancellationToken);

                if (messageString is null)
                    break;

                JsonElement payload;
                try
                {
                    payload = JsonSerializer.Deserialize<JsonElement>(messageString);
                }
                catch (JsonException ex)
                {
                    Console.WriteLine(ex.ToString());
                    await connection.SendErrorAsync("Invalid JSON", cancellationToken);
                    continue;
                }

                if (!JsonPayloadReader.TryGetAction(payload, out var action))
                {
                    await connection.SendErrorAsync("Missing action", cancellationToken);
                    continue;
                }

                var context = new MessageContext
                {
                    Connection = connection,
                    Session = session,
                    Payload = payload,
                    CancellationToken = cancellationToken
                };

                await dispatcher.DispatchAsync(action, context);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Server or client shutdown
        }
        catch (WebSocketException ex)
        {
            Console.WriteLine(ex.ToString());
        }
        catch (Exception ex)
        {
            Console.WriteLine(ex.ToString());
        }
        finally
        {
            if (session.Username is not null)
            {
                chatService.DisconnectUser(session.Username, connection);
            }
        }
    }
}
