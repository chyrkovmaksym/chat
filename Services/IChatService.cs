using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public interface IChatService
{
    bool IsValidUsername(string? username, out string? normalized);

    Task<string?> ConnectUserAsync(
        Guid userId,
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken);

    Task<Guid> SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string target,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken);

    Task<Guid> SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken);

    Task<ChatGroup> CreateGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task AddGroupMemberAsync(
        Guid userId,
        string username,
        string groupName,
        string targetUsername,
        CancellationToken cancellationToken);

    Task DeleteGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task DeletePrivateConversationAsync(
        Guid userId,
        string username,
        Guid peerUserId,
        CancellationToken cancellationToken);

    Task LeaveGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task DisconnectUserAsync(
        string username,
        Guid? userId,
        ClientConnection connection,
        CancellationToken cancellationToken);

    IReadOnlyList<string> GetOnlineUsernames();

    Task<IReadOnlyList<GroupSummary>> GetGroupsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetGroupMembersAsync(
        string groupName,
        CancellationToken cancellationToken);
}
