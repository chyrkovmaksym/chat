using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Infrastructure.Persistence;

namespace ParallelChatServer.Application.Auth;

public sealed class RefreshTokenService(
    ChatDbContext db,
    IOptions<JwtOptions> jwtOptions) : IRefreshTokenService
{
    public async Task<string> CreateAsync(User user, CancellationToken cancellationToken = default)
    {
        var rawToken = GenerateRawToken();
        var entity = new RefreshToken
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            TokenHash = Hash(rawToken),
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = DateTime.UtcNow.AddDays(jwtOptions.Value.RefreshTokenDays)
        };

        db.RefreshTokens.Add(entity);
        await db.SaveChangesAsync(cancellationToken);
        return rawToken;
    }

    public async Task<User?> ValidateAndConsumeAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        var hash = Hash(refreshToken);
        var entity = await db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(
                t => t.TokenHash == hash && t.RevokedAt == null,
                cancellationToken);

        if (entity is null || entity.ExpiresAt <= DateTime.UtcNow)
            return null;

        entity.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
        return entity.User;
    }

    public async Task RevokeAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        var hash = Hash(refreshToken);
        var entity = await db.RefreshTokens
            .FirstOrDefaultAsync(t => t.TokenHash == hash && t.RevokedAt == null, cancellationToken);

        if (entity is null)
            return;

        entity.RevokedAt = DateTime.UtcNow;
        await db.SaveChangesAsync(cancellationToken);
    }

    private static string GenerateRawToken()
    {
        var bytes = RandomNumberGenerator.GetBytes(64);
        return Convert.ToBase64String(bytes);
    }

    private static string Hash(string token)
    {
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(token));
        return Convert.ToHexString(bytes);
    }
}
