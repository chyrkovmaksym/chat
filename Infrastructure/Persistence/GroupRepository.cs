using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using ParallelChatServer.Application.Files;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Infrastructure.Persistence;

public sealed class GroupRepository(
    ChatDbContext db,
    IMessageRepository messageRepository,
    IFileStorageService fileStorage) : IGroupRepository
{
    public async Task<ChatGroup> CreateGroupAsync(
        string groupName,
        Guid creatorUserId,
        CancellationToken cancellationToken = default)
    {
        var normalized = NormalizeGroupName(groupName);
        var exists = await db.ChatGroups.AnyAsync(g => g.Name == normalized, cancellationToken);
        if (exists)
            throw new InvalidOperationException($"Group '{normalized}' already exists.");

        var group = new ChatGroup
        {
            Id = Guid.NewGuid(),
            Name = normalized,
            CreatorUserId = creatorUserId,
            CreatedAt = DateTime.UtcNow,
        };

        db.ChatGroups.Add(group);
        db.GroupMembers.Add(new GroupMember
        {
            GroupId = group.Id,
            UserId = creatorUserId,
            JoinedAt = DateTime.UtcNow,
        });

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
            JoinedAt = DateTime.UtcNow,
        });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateException)
        {
            return false;
        }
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

    public Task<bool> IsOwnerAsync(
        Guid groupId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.ChatGroups.AnyAsync(
            g => g.Id == groupId && g.CreatorUserId == userId,
            cancellationToken);

    public async Task<IReadOnlyList<GroupSummary>> GetGroupsForUserWithMetaAsync(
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
                (m, g) => new { g.Id, g.Name, IsOwner = g.CreatorUserId == userId })
            .OrderBy(x => x.Name)
            .Select(x => new GroupSummary(x.Id, x.Name, x.IsOwner))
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

    public Task<ChatGroup?> GetByIdAsync(Guid groupId, CancellationToken cancellationToken = default) =>
        db.ChatGroups.AsNoTracking()
            .FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);

    public async Task<bool> DeleteGroupAsync(Guid groupId, CancellationToken cancellationToken = default)
    {
        var group = await db.ChatGroups.FirstOrDefaultAsync(g => g.Id == groupId, cancellationToken);
        if (group is null)
            return false;

        IReadOnlyList<Guid> fileIds;
        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);
        try
        {
            fileIds = await messageRepository.RemoveGroupMessageRowsAsync(groupId, cancellationToken);
            await db.GroupMembers.Where(m => m.GroupId == groupId).ExecuteDeleteAsync(cancellationToken);
            db.ChatGroups.Remove(group);
            await db.SaveChangesAsync(cancellationToken);
            await tx.CommitAsync(cancellationToken);
        }
        catch
        {
            await tx.RollbackAsync(cancellationToken);
            throw;
        }

        await fileStorage.DeleteUnreferencedAsync(fileIds, cancellationToken);
        return true;
    }

    private static string NormalizeGroupName(string groupName) =>
        groupName.Trim().ToLowerInvariant();
}
