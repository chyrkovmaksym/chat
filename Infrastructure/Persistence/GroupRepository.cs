using Microsoft.EntityFrameworkCore;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Infrastructure.Persistence;

public sealed class GroupRepository(ChatDbContext db) : IGroupRepository
{
    public async Task<ChatGroup> GetOrCreateGroupAsync(
        string groupName,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeGroupName(groupName);
        var existing = await db.ChatGroups
            .FirstOrDefaultAsync(g => g.Name == normalized, cancellationToken);

        if (existing is not null)
            return existing;

        var group = new ChatGroup
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            CreatedAt = DateTime.UtcNow
        };

        db.ChatGroups.Add(group);
        await db.SaveChangesAsync(cancellationToken);
        return group;
    }

    public async Task<bool> AddMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var exists = await db.GroupMembers
            .AnyAsync(m => m.GroupId == groupId && m.UserId == userId, cancellationToken);

        if (exists)
            return false;

        db.GroupMembers.Add(new GroupMember
        {
            GroupId = groupId,
            UserId = userId,
            JoinedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public async Task<bool> RemoveMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var member = await db.GroupMembers
            .FirstOrDefaultAsync(m => m.GroupId == groupId && m.UserId == userId, cancellationToken);

        if (member is null)
            return false;

        db.GroupMembers.Remove(member);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }

    public Task<bool> IsMemberAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.GroupMembers.AnyAsync(m => m.GroupId == groupId && m.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetGroupsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        return await db.GroupMembers
            .AsNoTracking()
            .Where(m => m.UserId == userId)
            .Join(
                db.ChatGroups,
                m => m.GroupId,
                g => g.Id,
                (_, g) => g.Name)
            .OrderBy(n => n)
            .ToListAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<string>> GetMemberUsernamesAsync(
        Guid groupId,
        CancellationToken cancellationToken = default)
    {
        return await db.GroupMembers
            .AsNoTracking()
            .Where(m => m.GroupId == groupId)
            .Select(m => m.User.Username)
            .OrderBy(u => u)
            .ToListAsync(cancellationToken);
    }

    public Task<ChatGroup?> GetByNameAsync(string groupName, CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeGroupName(groupName);
        return db.ChatGroups.AsNoTracking()
            .FirstOrDefaultAsync(g => g.Name == normalized, cancellationToken);
    }

    private static string NormalizeGroupName(string groupName) =>
        groupName.Trim().ToLowerInvariant();
}
