using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public interface IChatService
{
    bool IsValidUsername(string? username, out string? normalized);

    Task<string?> RegisterUserAsync(
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken);

    Task SendPrivateMessageAsync(
        string sender,
        string target,
        string message,
        CancellationToken cancellationToken);

    Task JoinGroupAsync(
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task LeaveGroupAsync(
        string username,
        string groupName,
        CancellationToken cancellationToken);

    Task SendGroupMessageAsync(
        string sender,
        string groupName,
        string message,
        CancellationToken cancellationToken);

    Task DisconnectUserAsync(
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken);

    IReadOnlyList<string> GetOnlineUsernames();

    IReadOnlyList<string> GetGroupsForUser(string username);

    IReadOnlyList<string> GetGroupMembers(string groupName);
}
