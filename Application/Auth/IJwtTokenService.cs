using System.Security.Claims;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Application.Auth;

public interface IJwtTokenService
{
    AuthTokens CreateAccessToken(User user);

    bool TryValidateAccessToken(string token, out ClaimsPrincipal? principal);
}
