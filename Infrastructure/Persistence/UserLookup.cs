using Microsoft.EntityFrameworkCore;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Infrastructure.Persistence;

public sealed class UserLookup(ChatDbContext db) : IUserLookup
{
    public Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .FirstOrDefaultAsync(
                u => u.Username.ToLower() == username.ToLower(),
                cancellationToken);

    public Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        db.Users.AsNoTracking()
            .FirstOrDefaultAsync(u => u.Id == userId, cancellationToken);

    public async Task<IReadOnlyList<User>> SearchByUsernamePrefixAsync(
        string query,
        Guid excludeUserId,
        int limit,
        CancellationToken cancellationToken = default)
    {
        var normalized = query.Trim().ToLowerInvariant();
        if (normalized.Length == 0)
            return Array.Empty<User>();

        var take = Math.Clamp(limit, 1, 50);
        return await db.Users
            .AsNoTracking()
            .Where(u => u.Id != excludeUserId && u.Username.ToLower().StartsWith(normalized))
            .OrderBy(u => u.Username)
            .Take(take)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<User>> GetByUsernamesAsync(
        IReadOnlyList<string> usernames,
        CancellationToken cancellationToken = default)
    {
        if (usernames.Count == 0)
            return Array.Empty<User>();

        var normalized = usernames
            .Select(u => u.Trim().ToLowerInvariant())
            .Where(u => u.Length > 0)
            .Distinct()
            .ToList();

        if (normalized.Count == 0)
            return Array.Empty<User>();

        return await db.Users
            .AsNoTracking()
            .Where(u => normalized.Contains(u.Username.ToLower()))
            .ToListAsync(cancellationToken);
    }
}
