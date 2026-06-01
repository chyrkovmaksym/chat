using System.Collections.Concurrent;
using System.Net.WebSockets;
using Microsoft.Extensions.Options;
using ParallelChatServer.Configuration;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Services;

public sealed class ChatService(
    IOptions<ChatOptions> options,
    IConnectionRegistry registry,
    IPresenceNotifier presence,
    ILogger<ChatService> logger) : IChatService
{
    private readonly ChatOptions _options = options.Value;
    private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _offlineMessages = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _groups = new();

    public bool IsValidUsername(string? username, out string? normalized)
    {
        normalized = username?.Trim();

        if (string.IsNullOrEmpty(normalized))
            return false;

        if (normalized.Length > _options.MaxUsernameLength)
            return false;

        return normalized.All(c => !char.IsWhiteSpace(c));
    }

    public async Task<string?> RegisterUserAsync(
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        var replaced = registry.ReplaceConnection(username, connection);

        if (replaced is not null)
        {
            await replaced.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "Replaced by new connection",
                cancellationToken);
        }

        logger.LogInformation("User connected: {Username}", username);

        await FlushOfflineMessagesAsync(username, connection, cancellationToken);

        await presence.BroadcastEventAsync(
            ServerEvents.UserOnline,
            new { username },
            exclude: connection,
            cancellationToken: cancellationToken);

        return username;
    }

    public async Task SendPrivateMessageAsync(
        string sender,
        string target,
        string message,
        CancellationToken cancellationToken)
    {
        var sentAt = DateTimeOffset.UtcNow;
        var payload = ChatMessagePayloads.Private(sender, target, message, sentAt);
        var serialized = ServerMessageFactory.CreateMessage(payload);

        if (registry.TryGetConnection(target, out var targetConnection))
        {
            await targetConnection.SendMessageAsync(payload, cancellationToken);
            return;
        }

        var queue = _offlineMessages.GetOrAdd(target, _ => new ConcurrentQueue<string>());
        EnqueueOfflineMessage(queue, serialized);
        logger.LogInformation("Saved offline private message for {Target}", target);
    }

    public async Task JoinGroupAsync(
        string username,
        string groupName,
        CancellationToken cancellationToken)
    {
        var groupUsers = _groups.GetOrAdd(groupName, _ => new ConcurrentDictionary<string, byte>());
        groupUsers.TryAdd(username, 0);
        logger.LogInformation("{Username} joined group {GroupName}", username, groupName);

        await presence.SendEventToGroupMembersAsync(
            groupName,
            groupUsers.Keys,
            ServerEvents.GroupJoined,
            new { group = groupName, username },
            excludeUsername: null,
            cancellationToken: cancellationToken);
    }

    public async Task LeaveGroupAsync(
        string username,
        string groupName,
        CancellationToken cancellationToken)
    {
        if (!_groups.TryGetValue(groupName, out var members))
            return;

        members.TryRemove(username, out _);

        if (members.IsEmpty)
            _groups.TryRemove(groupName, out _);

        logger.LogInformation("{Username} left group {GroupName}", username, groupName);

        await presence.SendEventToGroupMembersAsync(
            groupName,
            members.Keys.Append(username),
            ServerEvents.GroupLeft,
            new { group = groupName, username },
            cancellationToken: cancellationToken);
    }

    public async Task SendGroupMessageAsync(
        string sender,
        string groupName,
        string message,
        CancellationToken cancellationToken)
    {
        if (!_groups.TryGetValue(groupName, out var members))
            return;

        var sentAt = DateTimeOffset.UtcNow;
        var payload = ChatMessagePayloads.Group(groupName, sender, message, sentAt);

        var tasks = new List<Task>();
        foreach (var member in members.Keys)
        {
            if (string.Equals(member, sender, StringComparison.Ordinal))
                continue;

            if (!registry.TryGetConnection(member, out var connection))
                continue;

            tasks.Add(connection.SendMessageAsync(payload, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    public async Task DisconnectUserAsync(
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        if (!registry.TryRemove(username, connection))
            return;

        logger.LogInformation("User disconnected: {Username}", username);
        RemoveUserFromAllGroups(username);

        await presence.BroadcastEventAsync(
            ServerEvents.UserOffline,
            new { username },
            cancellationToken: cancellationToken);
    }

    public IReadOnlyList<string> GetOnlineUsernames() => registry.GetOnlineUsernames();

    public IReadOnlyList<string> GetGroupsForUser(string username)
    {
        var result = new List<string>();
        foreach (var (groupName, members) in _groups)
        {
            if (members.ContainsKey(username))
                result.Add(groupName);
        }

        return result.OrderBy(static g => g, StringComparer.Ordinal).ToArray();
    }

    public IReadOnlyList<string> GetGroupMembers(string groupName)
    {
        if (!_groups.TryGetValue(groupName, out var members))
            return Array.Empty<string>();

        return members.Keys.OrderBy(static u => u, StringComparer.Ordinal).ToArray();
    }

    private async Task FlushOfflineMessagesAsync(
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        if (!_offlineMessages.TryGetValue(username, out var queue))
            return;

        while (queue.TryDequeue(out var offlineMsg))
        {
            await connection.SendTextAsync(offlineMsg, cancellationToken);
        }

        if (queue.IsEmpty)
            _offlineMessages.TryRemove(username, out _);
    }

    private void EnqueueOfflineMessage(ConcurrentQueue<string> queue, string message)
    {
        queue.Enqueue(message);

        while (queue.Count > _options.MaxOfflineMessagesPerUser && queue.TryDequeue(out _))
        {
        }
    }

    private void RemoveUserFromAllGroups(string username)
    {
        foreach (var (groupName, members) in _groups)
        {
            members.TryRemove(username, out _);

            if (members.IsEmpty)
                _groups.TryRemove(groupName, out _);
        }
    }
}
