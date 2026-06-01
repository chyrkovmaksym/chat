using System.Net.WebSockets;
using ParallelChatServer.Application.Auth;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Services;

public sealed class ChatService(
    IUsernameValidator usernameValidator,
    IConnectionRegistry registry,
    IPresenceNotifier presence,
    IMessageDeliveryService delivery,
    IGroupRepository groupRepository,
    IEventLogService eventLog,
    ILogger<ChatService> logger) : IChatService
{
    public bool IsValidUsername(string? username, out string? normalized) =>
        usernameValidator.IsValid(username, out normalized);

    public async Task<string?> ConnectUserAsync(
        Guid userId,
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

        await delivery.FlushPendingAsync(userId, username, connection, cancellationToken);

        await presence.BroadcastEventAsync(
            ServerEvents.UserOnline,
            new { username },
            exclude: connection,
            cancellationToken: cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.UserConnected,
            userId,
            new { username },
            cancellationToken);

        return username;
    }

    public Task SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string target,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken) =>
        delivery.SendPrivateMessageAsync(senderId, senderUsername, target, message, options, cancellationToken);

    public async Task JoinGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetOrCreateGroupAsync(groupName, cancellationToken);
        await groupRepository.AddMemberAsync(group.Id, userId, cancellationToken);

        logger.LogInformation("{Username} joined group {GroupName}", username, group.Name);

        await eventLog.LogAsync(
            AuditEventTypes.GroupJoined,
            userId,
            new { group = group.Name, username },
            cancellationToken);

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
        await presence.SendEventToGroupMembersAsync(
            group.Name,
            members,
            ServerEvents.GroupJoined,
            new { group = group.Name, username },
            excludeUsername: null,
            cancellationToken: cancellationToken);
    }

    public async Task LeaveGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken);
        if (group is null)
            return;

        await groupRepository.RemoveMemberAsync(group.Id, userId, cancellationToken);

        logger.LogInformation("{Username} left group {GroupName}", username, group.Name);

        await eventLog.LogAsync(
            AuditEventTypes.GroupLeft,
            userId,
            new { group = group.Name, username },
            cancellationToken);

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
        var notifyMembers = members.Append(username).Distinct(StringComparer.Ordinal);
        await presence.SendEventToGroupMembersAsync(
            group.Name,
            notifyMembers,
            ServerEvents.GroupLeft,
            new { group = group.Name, username },
            cancellationToken: cancellationToken);
    }

    public Task SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken) =>
        delivery.SendGroupMessageAsync(senderId, senderUsername, groupName, message, options, cancellationToken);

    public async Task DisconnectUserAsync(
        string username,
        Guid? userId,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        if (!registry.TryRemove(username, connection))
            return;

        logger.LogInformation("User disconnected: {Username}", username);

        await presence.BroadcastEventAsync(
            ServerEvents.UserOffline,
            new { username },
            cancellationToken: cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.UserDisconnected,
            userId,
            new { username },
            cancellationToken);
    }

    public IReadOnlyList<string> GetOnlineUsernames() => registry.GetOnlineUsernames();

    public Task<IReadOnlyList<string>> GetGroupsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        groupRepository.GetGroupsForUserAsync(userId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetGroupMembersAsync(
        string groupName,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken);
        if (group is null)
            return Array.Empty<string>();

        return await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
    }
}
