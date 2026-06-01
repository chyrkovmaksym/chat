using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Application.Persistence;

public interface IGroupRepository
{
    Task<ChatGroup> CreateGroupAsync(
        string groupName,
        Guid creatorUserId,
        CancellationToken cancellationToken = default);

    Task<bool> AddMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<bool> RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsOwnerAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<GroupSummary>> GetGroupsForUserWithMetaAsync(
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetMemberUsernamesAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ChatGroup?> GetByNameAsync(string groupName, CancellationToken cancellationToken = default);

    Task<ChatGroup?> GetByIdAsync(Guid groupId, CancellationToken cancellationToken = default);

    Task<bool> DeleteGroupAsync(Guid groupId, CancellationToken cancellationToken = default);
}
