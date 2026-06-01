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

    void JoinGroup(string username, string groupName);

    Task SendGroupMessageAsync(
        string sender,
        string groupName,
        string message,
        CancellationToken cancellationToken);

    void DisconnectUser(string username, ClientConnection connection);
}
