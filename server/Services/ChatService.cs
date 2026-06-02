using System.Net.WebSockets;
using ParallelChatServer.Application.Auth;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Services;

public sealed class ChatService(
    IUsernameValidator usernameValidator,
    IConnectionRegistry registry,
    IPresenceGraceService presenceGrace,
    IPresenceNotifier presence,
    IMessageDeliveryService delivery,
    IGroupRepository groupRepository,
    IMessageRepository messageRepository,
    IUserLookup userLookup,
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
            try
            {
                await replaced.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Replaced by new connection",
                    cancellationToken);
            }
            catch (WebSocketException ex)
            {
                logger.LogWarning(
                    ex,
                    "Could not gracefully close replaced connection for {Username}",
                    username);
            }
        }

        presenceGrace.CancelPendingOffline(username);

        logger.LogInformation("User connected: {Username}", username);

        await delivery.FlushPendingAsync(userId, username, connection, cancellationToken);

        await presence.BroadcastEventAsync(
            ServerEvents.UserOnline,
            new { username, userId },
            exclude: connection,
            cancellationToken: cancellationToken);

        await BroadcastOnlineUsersSnapshotAsync(cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.UserConnected,
            userId,
            new { username },
            cancellationToken);

        return username;
    }

    public Task<Guid> SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string target,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken) =>
        delivery.SendPrivateMessageAsync(senderId, senderUsername, target, message, options, cancellationToken);

    public Task<Guid> SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken) =>
        delivery.SendGroupMessageAsync(senderId, senderUsername, groupName, message, options, cancellationToken);

    public async Task<ChatGroup> CreateGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.CreateGroupAsync(groupName, userId, cancellationToken);

        logger.LogInformation("{Username} created group {GroupName}", username, group.Name);

        await eventLog.LogAsync(
            AuditEventTypes.GroupJoined,
            userId,
            new { group = group.Name, username, created = true },
            cancellationToken);

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
        await presence.SendEventToGroupMembersAsync(
            group.Name,
            members,
            ServerEvents.GroupCreated,
            new { group = group.Name, groupId = group.Id, owner = username },
            excludeUsername: null,
            cancellationToken: cancellationToken);

        await NotifyGroupsListAsync(members, cancellationToken);

        return group;
    }

    public async Task AddGroupMemberAsync(
        Guid userId,
        string username,
        string groupName,
        string targetUsername,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken)
            ?? throw new InvalidOperationException($"Group '{groupName}' not found.");

        if (!await groupRepository.IsOwnerAsync(group.Id, userId, cancellationToken))
            throw new UnauthorizedAccessException("Only the group owner can add members.");

        var target = await userLookup.GetByUsernameAsync(targetUsername, cancellationToken)
            ?? throw new InvalidOperationException($"User '{targetUsername}' not found.");

        if (!await groupRepository.AddMemberAsync(group.Id, target.Id, cancellationToken))
            return;

        await delivery.PostGroupSystemMessageAsync(
            group.Id,
            group.Name,
            target.Id,
            $"{target.Username} joined the group",
            cancellationToken: cancellationToken);

        logger.LogInformation(
            "{Owner} added {Target} to group {GroupName}",
            username,
            target.Username,
            group.Name);

        await eventLog.LogAsync(
            AuditEventTypes.GroupJoined,
            userId,
            new { group = group.Name, username = target.Username, invitedBy = username },
            cancellationToken);

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
        await presence.SendEventToGroupMembersAsync(
            group.Name,
            members,
            ServerEvents.GroupMemberAdded,
            new { group = group.Name, groupId = group.Id, username = target.Username },
            excludeUsername: null,
            cancellationToken: cancellationToken);

        await presence.SendEventToUsersAsync(
            [target.Username],
            ServerEvents.GroupJoined,
            new { group = group.Name, groupId = group.Id, username = target.Username },
            cancellationToken: cancellationToken);

        await NotifyGroupsListAsync(members.Append(target.Username).Distinct(), cancellationToken);
    }

    public async Task DeleteGroupAsync(
        Guid userId,
        string username,
        string groupName,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken)
            ?? throw new InvalidOperationException($"Group '{groupName}' not found.");

        if (!await groupRepository.IsOwnerAsync(group.Id, userId, cancellationToken))
            throw new UnauthorizedAccessException("Only the group owner can delete the group.");

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
        await groupRepository.DeleteGroupAsync(group.Id, cancellationToken);

        logger.LogInformation("{Username} deleted group {GroupName}", username, group.Name);

        await presence.SendEventToUsersAsync(
            members,
            ServerEvents.GroupDeleted,
            new { group = group.Name, groupId = group.Id },
            cancellationToken: cancellationToken);

        await NotifyGroupsListAsync(members, cancellationToken);
    }

    public async Task DeletePrivateConversationAsync(
        Guid userId,
        string username,
        Guid peerUserId,
        CancellationToken cancellationToken)
    {
        var peer = await userLookup.GetByIdAsync(peerUserId, cancellationToken)
            ?? throw new InvalidOperationException("Peer user not found.");

        await messageRepository.DeletePrivateConversationAsync(userId, peer.Id, cancellationToken);

        logger.LogInformation(
            "{Username} deleted private conversation with {Peer}",
            username,
            peer.Username);

        if (registry.TryGetConnection(username, out _))
        {
            await presence.SendEventToUsersAsync(
                [username],
                ServerEvents.ConversationDeleted,
                new { kind = "private", peerUserId = peer.Id, peer = peer.Username },
                cancellationToken: cancellationToken);
        }

        if (registry.TryGetConnection(peer.Username, out _))
        {
            await presence.SendEventToUsersAsync(
                [peer.Username],
                ServerEvents.ConversationDeleted,
                new { kind = "private", peerUserId = userId, peer = username },
                cancellationToken: cancellationToken);
        }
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

        if (await groupRepository.IsOwnerAsync(group.Id, userId, cancellationToken))
            throw new InvalidOperationException("Group owner cannot leave; delete the group instead.");

        if (!await groupRepository.IsMemberAsync(group.Id, userId, cancellationToken))
            return;

        if (!await groupRepository.RemoveMemberAsync(group.Id, userId, cancellationToken))
            return;

        await delivery.PostGroupSystemMessageAsync(
            group.Id,
            group.Name,
            userId,
            $"{username} left the group",
            excludeUsername: username,
            cancellationToken);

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
            new { group = group.Name, groupId = group.Id, username },
            excludeUsername: null,
            cancellationToken: cancellationToken);

        await NotifyGroupsListAsync(notifyMembers, cancellationToken);
    }

    public async Task DisconnectUserAsync(
        string username,
        Guid? userId,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        if (!registry.TryRemove(username, connection))
            return;

        logger.LogInformation(
            "User disconnected: {Username} (offline grace scheduled)",
            username);

        var capturedUserId = userId;
        presenceGrace.ScheduleOffline(
            username,
            async ct =>
            {
                await presence.BroadcastEventAsync(
                    ServerEvents.UserOffline,
                    new { username, userId = capturedUserId },
                    cancellationToken: ct);

                await BroadcastOnlineUsersSnapshotAsync(ct);

                await eventLog.LogAsync(
                    AuditEventTypes.UserDisconnected,
                    capturedUserId,
                    new { username },
                    ct);
            });
    }

    public IReadOnlyList<string> GetOnlineUsernames() => registry.GetOnlineUsernames();

    public Task<IReadOnlyList<GroupSummary>> GetGroupsForUserAsync(
        Guid userId,
        CancellationToken cancellationToken) =>
        groupRepository.GetGroupsForUserWithMetaAsync(userId, cancellationToken);

    public async Task<IReadOnlyList<string>> GetGroupMembersAsync(
        string groupName,
        CancellationToken cancellationToken)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken);
        if (group is null)
            return Array.Empty<string>();

        return await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
    }

    private Task BroadcastOnlineUsersSnapshotAsync(CancellationToken cancellationToken)
    {
        var users = registry.GetOnlineUsernames();
        return presence.BroadcastEventAsync(
            ServerEvents.UsersList,
            new { users },
            cancellationToken: cancellationToken);
    }

    private async Task NotifyGroupsListAsync(
        IEnumerable<string> usernames,
        CancellationToken cancellationToken)
    {
        foreach (var member in usernames.Distinct(StringComparer.Ordinal))
        {
            if (!registry.TryGetConnection(member, out var connection))
                continue;

            var user = await userLookup.GetByUsernameAsync(member, cancellationToken);
            if (user is null)
                continue;

            var groups = await groupRepository.GetGroupsForUserWithMetaAsync(user.Id, cancellationToken);
            var payload = groups.Select(g => new { id = g.Id, name = g.Name, isOwner = g.IsOwner }).ToList();
            try
            {
                await connection.SendEventAsync(
                    null,
                    ServerEvents.GroupsList,
                    new { groups = payload },
                    cancellationToken);
            }
            catch
            {
                /* connection closed */
            }
        }
    }
}
