using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Application.Persistence;

public interface IGroupRepository
{
    Task<ChatGroup> GetOrCreateGroupAsync(string groupName, CancellationToken cancellationToken = default);

    Task<bool> AddMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<bool> RemoveMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<bool> IsMemberAsync(Guid groupId, Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetGroupsForUserAsync(Guid userId, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetMemberUsernamesAsync(Guid groupId, CancellationToken cancellationToken = default);

    Task<ChatGroup?> GetByNameAsync(string groupName, CancellationToken cancellationToken = default);
}
