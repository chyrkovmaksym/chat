using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Domain.Enums;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Application.Messaging;

public sealed class MessageDeliveryService(
    IOptions<ChatOptions> options,
    IMessageRepository messageRepository,
    IGroupRepository groupRepository,
    IUserLookup userLookup,
    IConnectionRegistry registry,
    IEventLogService eventLog,
    ILogger<MessageDeliveryService> logger) : IMessageDeliveryService
{
    public async Task SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string targetUsername,
        string message,
        CancellationToken cancellationToken = default)
    {
        var target = await userLookup.GetByUsernameAsync(targetUsername, cancellationToken);
        if (target is null)
        {
            logger.LogWarning("Private message target not found: {Target}", targetUsername);
            return;
        }

        var sentAt = DateTimeOffset.UtcNow;
        var entity = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderId = senderId,
            TargetUserId = target.Id,
            Content = message,
            ContentType = MessageContentType.TextPlain,
            CreatedAt = sentAt.UtcDateTime,
            DeliveryStatus = DeliveryStatus.Pending
        };

        await messageRepository.SaveAsync(entity, cancellationToken);
        await messageRepository.TrimPendingOverflowAsync(
            target.Id,
            options.Value.MaxOfflineMessagesPerUser,
            cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.MessageSent,
            senderId,
            new { messageId = entity.Id, kind = "private", target = targetUsername },
            cancellationToken);

        if (registry.TryGetConnection(targetUsername, out var connection))
        {
            await PushPrivateMessageAsync(entity, targetUsername, senderUsername, message, sentAt, connection, cancellationToken);
        }
    }

    public async Task SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        CancellationToken cancellationToken = default)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken);
        if (group is null)
            return;

        if (!await groupRepository.IsMemberAsync(group.Id, senderId, cancellationToken))
            return;

        var sentAt = DateTimeOffset.UtcNow;
        var entity = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderId = senderId,
            GroupId = group.Id,
            Content = message,
            ContentType = MessageContentType.TextPlain,
            CreatedAt = sentAt.UtcDateTime,
            DeliveryStatus = DeliveryStatus.Delivered
        };

        await messageRepository.SaveAsync(entity, cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.MessageSent,
            senderId,
            new { messageId = entity.Id, kind = "group", group = group.Name },
            cancellationToken);

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
        var payload = ChatMessagePayloads.Group(group.Name, senderUsername, message, sentAt, entity.Id);

        var tasks = new List<Task>();
        foreach (var member in members)
        {
            if (string.Equals(member, senderUsername, StringComparison.Ordinal))
                continue;

            if (!registry.TryGetConnection(member, out var connection))
                continue;

            tasks.Add(connection.SendMessageAsync(payload, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    public async Task FlushPendingAsync(
        Guid userId,
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken = default)
    {
        var pending = await messageRepository.GetPendingForUserAsync(
            userId,
            options.Value.MaxOfflineMessagesPerUser,
            cancellationToken);

        if (pending.Count == 0)
            return;

        var sentIds = new List<Guid>();
        foreach (var msg in pending)
        {
            var senderName = msg.Sender.Username;
            var sentAt = new DateTimeOffset(msg.CreatedAt, TimeSpan.Zero);
            var payload = ChatMessagePayloads.Private(
                senderName,
                username,
                msg.Content,
                sentAt,
                msg.Id);

            await connection.SendMessageAsync(payload, cancellationToken);
            sentIds.Add(msg.Id);
        }

        await messageRepository.MarkSentAsync(sentIds, cancellationToken);
        logger.LogInformation("Flushed {Count} pending messages for {Username}", sentIds.Count, username);
    }

    public async Task<bool> AcknowledgeMessageAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var updated = await messageRepository.MarkDeliveredAsync(messageId, userId, cancellationToken);
        if (!updated)
            return false;

        await eventLog.LogAsync(
            AuditEventTypes.MessageDelivered,
            userId,
            new { messageId },
            cancellationToken);

        return true;
    }

    private async Task PushPrivateMessageAsync(
        ChatMessage entity,
        string targetUsername,
        string senderUsername,
        string message,
        DateTimeOffset sentAt,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        var payload = ChatMessagePayloads.Private(
            senderUsername,
            targetUsername,
            message,
            sentAt,
            entity.Id);

        await connection.SendMessageAsync(payload, cancellationToken);
        await messageRepository.MarkSentAsync([entity.Id], cancellationToken);
    }
}
