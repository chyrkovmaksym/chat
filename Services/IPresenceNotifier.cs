using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public interface IPresenceNotifier
{
    Task BroadcastEventAsync(
        string eventName,
        object data,
        ClientConnection? exclude = null,
        string? requestId = null,
        CancellationToken cancellationToken = default);

    Task SendEventToGroupMembersAsync(
        string groupName,
        IEnumerable<string> memberUsernames,
        string eventName,
        object data,
        string? excludeUsername = null,
        string? requestId = null,
        CancellationToken cancellationToken = default);

    Task SendEventToUsersAsync(
        IEnumerable<string> usernames,
        string eventName,
        object data,
        string? requestId = null,
        CancellationToken cancellationToken = default);
}
