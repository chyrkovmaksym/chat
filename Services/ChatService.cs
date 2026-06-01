using System.Collections.Concurrent;
using System.Net.WebSockets;
using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public sealed class ChatService : IChatService
{
    public const int MaxOfflineMessagesPerUser = 100;
    public const int MaxUsernameLength = 32;

    private readonly ConcurrentDictionary<string, ClientConnection> _activeUsers = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<string>> _offlineMessages = new();
    private readonly ConcurrentDictionary<string, ConcurrentDictionary<string, byte>> _groups = new();

    public bool IsValidUsername(string? username, out string? normalized)
    {
        normalized = username?.Trim();

        if (string.IsNullOrEmpty(normalized))
            return false;

        if (normalized.Length > MaxUsernameLength)
            return false;

        return normalized.All(c => !char.IsWhiteSpace(c));
    }

    public async Task<string?> RegisterUserAsync(
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        ClientConnection? replaced = null;
        _activeUsers.AddOrUpdate(
            username,
            connection,
            (_, old) =>
            {
                replaced = old;
                return connection;
            });

        if (replaced is not null)
        {
            await replaced.CloseAsync(
                WebSocketCloseStatus.NormalClosure,
                "Replaced by new connection",
                cancellationToken);
        }

        Console.WriteLine($"[+] User connected: {username}");
        await FlushOfflineMessagesAsync(username, connection, cancellationToken);
        return username;
    }

    public async Task SendPrivateMessageAsync(
        string sender,
        string target,
        string message,
        CancellationToken cancellationToken)
    {
        var formattedMsg = $"[Private from {sender}]: {message}";

        if (_activeUsers.TryGetValue(target, out var targetConnection))
        {
            await targetConnection.SendTextAsync(formattedMsg, cancellationToken);
            return;
        }

        var queue = _offlineMessages.GetOrAdd(target, _ => new ConcurrentQueue<string>());
        EnqueueOfflineMessage(queue, formattedMsg);
        Console.WriteLine($"[*] Saved offline message for {target}");
    }

    public void JoinGroup(string username, string groupName)
    {
        var groupUsers = _groups.GetOrAdd(groupName, _ => new ConcurrentDictionary<string, byte>());
        groupUsers.TryAdd(username, 0);
        Console.WriteLine($"[*] {username} joined group {groupName}");
    }

    public async Task SendGroupMessageAsync(
        string sender,
        string groupName,
        string message,
        CancellationToken cancellationToken)
    {
        if (!_groups.TryGetValue(groupName, out var members))
            return;

        var formattedMsg = $"[{groupName}] {sender}: {message}";

        foreach (var member in members.Keys)
        {
            if (member == sender)
                continue;

            if (_activeUsers.TryGetValue(member, out var connection))
            {
                await connection.SendTextAsync(formattedMsg, cancellationToken);
            }
        }
    }

    public void DisconnectUser(string username, ClientConnection connection)
    {
        if (_activeUsers.TryGetValue(username, out var current) && ReferenceEquals(current, connection))
        {
            _activeUsers.TryRemove(username, out _);
            Console.WriteLine($"[-] User disconnected: {username}");
        }

        RemoveUserFromAllGroups(username);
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
        {
            _offlineMessages.TryRemove(username, out _);
        }
    }

    private static void EnqueueOfflineMessage(ConcurrentQueue<string> queue, string message)
    {
        queue.Enqueue(message);

        while (queue.Count > MaxOfflineMessagesPerUser && queue.TryDequeue(out _))
        {
            // Drop oldest messages when over limit
        }
    }

    private void RemoveUserFromAllGroups(string username)
    {
        foreach (var (groupName, members) in _groups)
        {
            members.TryRemove(username, out _);

            if (members.IsEmpty)
            {
                _groups.TryRemove(groupName, out _);
            }
        }
    }
}
