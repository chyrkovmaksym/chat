using System.Security.Claims;
using System.IdentityModel.Tokens.Jwt;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Messaging;
using ParallelChatServer.Services;

namespace ParallelChatServer.Application.Auth;

public sealed class WebSocketAuthService(IChatService chatService) : IWebSocketAuthService
{
    public async Task<bool> TryAuthenticateAsync(
        ClientSession session,
        ClaimsPrincipal principal,
        ClientConnection connection,
        CancellationToken cancellationToken = default)
    {
        if (session.IsAuthenticated)
            return true;

        if (!TryAuthenticate(session, principal))
            return false;

        await chatService.ConnectUserAsync(
            session.UserId!.Value,
            session.Username!,
            connection,
            cancellationToken);
        return true;
    }

    public bool TryAuthenticate(ClientSession session, ClaimsPrincipal principal)
    {
        var userIdClaim = principal.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var username = principal.FindFirstValue(ClaimTypes.Name)
            ?? principal.FindFirstValue(JwtRegisteredClaimNames.UniqueName);

        if (!Guid.TryParse(userIdClaim, out var userId) || string.IsNullOrWhiteSpace(username))
            return false;

        session.UserId = userId;
        session.Username = username;
        return true;
    }
}
