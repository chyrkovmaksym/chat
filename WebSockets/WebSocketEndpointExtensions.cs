using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.WebSockets;

public static class WebSocketEndpointExtensions
{
    public static void MapChatWebSocket(this WebApplication app)
    {
        app.Map("/ws", async (HttpContext context, WebSocketSessionLoop sessionLoop) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            var webSocket = await context.WebSockets.AcceptWebSocketAsync();
            await using var connection = new ClientConnection(webSocket);
            await sessionLoop.RunAsync(connection, context.RequestAborted);
        });
    }
}
