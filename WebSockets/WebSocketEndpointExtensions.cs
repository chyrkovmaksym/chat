using ParallelChatServer.Application.Auth;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Messaging;

namespace ParallelChatServer.WebSockets;

public static class WebSocketEndpointExtensions
{
    public static void MapChatWebSocket(this WebApplication app)
    {
        app.Map("/ws", async (HttpContext context, IServiceScopeFactory scopeFactory) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }

            var webSocket = await context.WebSockets.AcceptWebSocketAsync();
            await using var connection = new ClientConnection(webSocket);
            var session = new ClientSession();

            await using var scope = scopeFactory.CreateAsyncScope();
            var jwtTokenService = scope.ServiceProvider.GetRequiredService<IJwtTokenService>();
            var webSocketAuthService = scope.ServiceProvider.GetRequiredService<IWebSocketAuthService>();
            var sessionLoop = scope.ServiceProvider.GetRequiredService<WebSocketSessionLoop>();

            var accessToken = context.Request.Query["access_token"].FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(accessToken) &&
                jwtTokenService.TryValidateAccessToken(accessToken, out var principal) &&
                principal is not null)
            {
                await webSocketAuthService.TryAuthenticateAsync(
                    session,
                    principal,
                    connection,
                    context.RequestAborted);
            }

            await sessionLoop.RunAsync(connection, session, context.RequestAborted);
        });
    }
}
