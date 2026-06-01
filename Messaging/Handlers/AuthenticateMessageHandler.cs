using ParallelChatServer.Application.Auth;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class AuthenticateMessageHandler(
    IJwtTokenService jwtTokenService,
    IWebSocketAuthService webSocketAuthService) : IMessageHandler
{
    public string Action => ChatActions.Authenticate;

    public async Task HandleAsync(MessageContext context)
    {
        if (context.Session.IsAuthenticated)
        {
            await context.Connection.SendAckAsync(
                context.RequestId,
                new { username = context.Session.Username },
                context.CancellationToken);
            return;
        }

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "token", out var token))
        {
            await context.Connection.SendErrorAsync(
                "Missing token",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        if (!jwtTokenService.TryValidateAccessToken(token, out var principal) || principal is null)
        {
            await context.Connection.SendErrorAsync(
                "Invalid token",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        var authenticated = await webSocketAuthService.TryAuthenticateAsync(
            context.Session,
            principal,
            context.Connection,
            context.CancellationToken);

        if (!authenticated)
        {
            await context.Connection.SendErrorAsync(
                "Authentication failed",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        await context.Connection.SendAckAsync(
            context.RequestId,
            new { username = context.Session.Username },
            context.CancellationToken);
    }
}
