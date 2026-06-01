using System.Security.Claims;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Messaging;

namespace ParallelChatServer.Application.Auth;

public interface IWebSocketAuthService
{
    Task<bool> TryAuthenticateAsync(
        ClientSession session,
        ClaimsPrincipal principal,
        ClientConnection connection,
        CancellationToken cancellationToken = default);

    bool TryAuthenticate(ClientSession session, ClaimsPrincipal principal);
}
