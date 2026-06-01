using ParallelChatServer.Application.Messaging;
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

    Task SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string target,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken);

    Task JoinGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task LeaveGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken);

    Task DisconnectUserAsync(
        string username,
        Guid? userId,
        ClientConnection connection,
        CancellationToken cancellationToken);

    IReadOnlyList<string> GetOnlineUsernames();

    Task<IReadOnlyList<string>> GetGroupsForUserAsync(Guid userId, CancellationToken cancellationToken);

    Task<IReadOnlyList<string>> GetGroupMembersAsync(string groupName, CancellationToken cancellationToken);
}
