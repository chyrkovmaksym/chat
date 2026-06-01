using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;

namespace ParallelChatServer.Api;

internal static class HttpContextUserExtensions
{
    public static Guid? GetUserId(this ClaimsPrincipal user)
    {
        var claim = user.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? user.FindFirstValue(JwtRegisteredClaimNames.Sub);

        return Guid.TryParse(claim, out var userId) ? userId : null;
    }

    public static string? GetUsername(this ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.Name)
        ?? user.FindFirstValue(JwtRegisteredClaimNames.UniqueName);
}
