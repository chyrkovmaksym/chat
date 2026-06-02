using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Files;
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
    IAttachmentRepository attachmentRepository,
    IGroupRepository groupRepository,
    IUserLookup userLookup,
    IFileStorageService fileStorage,
    IConnectionRegistry registry,
    IPrivateDeliveryLock privateDeliveryLock,
    IEventLogService eventLog,
    ILogger<MessageDeliveryService> logger) : IMessageDeliveryService
{
    public async Task<Guid> SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string targetUsername,
        string message,
        MessageSendOptions sendOptions,
        CancellationToken cancellationToken = default)
    {
        var target = await userLookup.GetByUsernameAsync(targetUsername, cancellationToken);
        if (target is null)
        {
            logger.LogWarning("Private message target not found: {Target}", targetUsername);
            throw new InvalidOperationException($"User '{targetUsername}' not found.");
        }

        var attachmentFiles = await ResolveAttachmentsAsync(
            senderId,
            sendOptions.AttachmentIds,
            cancellationToken);

        var sentAt = DateTimeOffset.UtcNow;
        var entity = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderId = senderId,
            TargetUserId = target.Id,
            Content = message,
            ContentType = sendOptions.ContentType,
            CreatedAt = sentAt.UtcDateTime,
            DeliveryStatus = DeliveryStatus.Pending
        };

        await messageRepository.SaveAsync(entity, cancellationToken);

        if (attachmentFiles.Count > 0)
            await attachmentRepository.AddAttachmentsAsync(entity.Id, attachmentFiles.Select(f => f.Id), cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.MessageSent,
            senderId,
            new
            {
                messageId = entity.Id,
                kind = "private",
                target = targetUsername,
                contentType = sendOptions.ContentType.ToString(),
                attachmentCount = attachmentFiles.Count
            },
            cancellationToken);

        await using (await privateDeliveryLock.AcquireAsync(target.Id, cancellationToken))
        {
            var dropped = await messageRepository.TrimPendingOverflowAsync(
                target.Id,
                options.Value.MaxOfflineMessagesPerUser,
                cancellationToken);

            if (dropped.Count > 0)
            {
                await eventLog.LogAsync(
                    AuditEventTypes.MessageDropped,
                    senderId,
                    new
                    {
                        targetUserId = target.Id,
                        target = targetUsername,
                        count = dropped.Count,
                        messageIds = dropped
                    },
                    cancellationToken);
            }

            if (registry.TryGetConnection(target.Username, out var connection))
            {
                await PushPrivateMessageAsync(
                    entity,
                    target.Id,
                    target.Username,
                    senderId,
                    senderUsername,
                    message,
                    sentAt,
                    sendOptions.ContentType,
                    attachmentFiles,
                    connection,
                    cancellationToken);
            }
        }

        return entity.Id;
    }

    public async Task<Guid> SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions sendOptions,
        CancellationToken cancellationToken = default)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken);
        if (group is null)
            throw new InvalidOperationException($"Group '{groupName}' not found.");

        if (!await groupRepository.IsMemberAsync(group.Id, senderId, cancellationToken))
            throw new InvalidOperationException($"You are not a member of group '{groupName}'.");

        var attachmentFiles = await ResolveAttachmentsAsync(
            senderId,
            sendOptions.AttachmentIds,
            cancellationToken);

        var sentAt = DateTimeOffset.UtcNow;
        var entity = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderId = senderId,
            GroupId = group.Id,
            Content = message,
            ContentType = sendOptions.ContentType,
            CreatedAt = sentAt.UtcDateTime,
            DeliveryStatus = DeliveryStatus.Delivered
        };

        await messageRepository.SaveAsync(entity, cancellationToken);

        if (attachmentFiles.Count > 0)
            await attachmentRepository.AddAttachmentsAsync(entity.Id, attachmentFiles.Select(f => f.Id), cancellationToken);

        await eventLog.LogAsync(
            AuditEventTypes.MessageSent,
            senderId,
            new
            {
                messageId = entity.Id,
                kind = "group",
                group = group.Name,
                contentType = sendOptions.ContentType.ToString(),
                attachmentCount = attachmentFiles.Count
            },
            cancellationToken);

        var attachmentPayload = BuildAttachmentPayloads(attachmentFiles);
        var payload = ChatMessagePayloads.Group(
            group.Name,
            group.Id,
            senderUsername,
            senderId,
            message,
            sentAt,
            entity.Id,
            sendOptions.ContentType,
            attachmentPayload);

        var members = await groupRepository.GetMemberUsernamesAsync(group.Id, cancellationToken);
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

        return entity.Id;
    }

    public async Task<Guid> PostGroupSystemMessageAsync(
        Guid groupId,
        string groupName,
        Guid actorUserId,
        string text,
        string? excludeUsername = null,
        CancellationToken cancellationToken = default)
    {
        var sentAt = DateTimeOffset.UtcNow;
        var entity = new ChatMessage
        {
            Id = Guid.NewGuid(),
            SenderId = actorUserId,
            GroupId = groupId,
            Content = text,
            ContentType = MessageContentType.System,
            CreatedAt = sentAt.UtcDateTime,
            DeliveryStatus = DeliveryStatus.Delivered
        };

        await messageRepository.SaveAsync(entity, cancellationToken);

        var payload = ChatMessagePayloads.GroupSystem(
            groupName,
            groupId,
            text,
            sentAt,
            entity.Id);

        var members = await groupRepository.GetMemberUsernamesAsync(groupId, cancellationToken);
        var tasks = new List<Task>();
        foreach (var member in members)
        {
            if (!string.IsNullOrEmpty(excludeUsername) &&
                string.Equals(member, excludeUsername, StringComparison.Ordinal))
            {
                continue;
            }

            if (!registry.TryGetConnection(member, out var connection))
                continue;

            tasks.Add(connection.SendMessageAsync(payload, cancellationToken));
        }

        await Task.WhenAll(tasks);

        return entity.Id;
    }

    public async Task FlushPendingAsync(
        Guid userId,
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken = default)
    {
        await using (await privateDeliveryLock.AcquireAsync(userId, cancellationToken))
        {
            var pending = await messageRepository.GetPendingForUserAsync(
                userId,
                options.Value.MaxOfflineMessagesPerUser,
                cancellationToken);

            if (pending.Count == 0)
                return;

            var messageIds = pending.Select(m => m.Id).ToList();
            var allAttachments = await attachmentRepository.GetForMessagesAsync(messageIds, cancellationToken);
            var attachmentsByMessage = allAttachments
                .GroupBy(a => a.MessageId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var sentIds = new List<Guid>();
            foreach (var msg in pending)
            {
                var senderName = msg.Sender.Username;
                var sentAt = new DateTimeOffset(msg.CreatedAt, TimeSpan.Zero);
                attachmentsByMessage.TryGetValue(msg.Id, out var attachments);
                var attachmentPayload = BuildAttachmentPayloads(attachments ?? []);

                var payload = ChatMessagePayloads.Private(
                    senderName,
                    msg.SenderId,
                    username,
                    userId,
                    msg.Content,
                    sentAt,
                    msg.Id,
                    msg.ContentType,
                    attachmentPayload);

                if (await connection.SendMessageAsync(payload, cancellationToken))
                    sentIds.Add(msg.Id);
            }

            if (sentIds.Count > 0)
            {
                await messageRepository.MarkSentAsync(sentIds, cancellationToken);
                logger.LogInformation(
                    "Flushed {Count} pending messages for {Username}",
                    sentIds.Count,
                    username);
            }
        }
    }

    public async Task<bool> AcknowledgeMessageAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        if (await messageRepository.MarkDeliveredAsync(messageId, userId, cancellationToken))
        {
            await eventLog.LogAsync(
                AuditEventTypes.MessageDelivered,
                userId,
                new { messageId },
                cancellationToken);
            return true;
        }

        return await messageRepository.IsDeliveredToUserAsync(
            messageId,
            userId,
            cancellationToken);
    }

    private async Task<IReadOnlyList<StoredFile>> ResolveAttachmentsAsync(
        Guid senderId,
        IReadOnlyList<Guid> attachmentIds,
        CancellationToken cancellationToken)
    {
        if (attachmentIds.Count == 0)
            return Array.Empty<StoredFile>();

        var files = await fileStorage.GetByIdsForUserAsync(attachmentIds, senderId, cancellationToken);
        if (files.Count != attachmentIds.Count)
            throw new InvalidOperationException("One or more attachmentIds are invalid or not owned by sender.");

        return files;
    }

    private static IReadOnlyList<object> BuildAttachmentPayloads(IEnumerable<StoredFile> files) =>
        files.Select(f => ChatMessagePayloads.AttachmentMetadata(f.Id, f.FileName, f.MimeType, f.Size)).Cast<object>().ToList();

    private static IReadOnlyList<object> BuildAttachmentPayloads(IEnumerable<AttachmentInfo> attachments) =>
        attachments
            .Select(a => ChatMessagePayloads.AttachmentMetadata(a.FileId, a.FileName, a.MimeType, a.Size))
            .Cast<object>()
            .ToList();

    private async Task PushPrivateMessageAsync(
        ChatMessage entity,
        Guid targetUserId,
        string targetUsername,
        Guid senderId,
        string senderUsername,
        string message,
        DateTimeOffset sentAt,
        MessageContentType contentType,
        IReadOnlyList<StoredFile> attachmentFiles,
        ClientConnection connection,
        CancellationToken cancellationToken)
    {
        var payload = ChatMessagePayloads.Private(
            senderUsername,
            senderId,
            targetUsername,
            targetUserId,
            message,
            sentAt,
            entity.Id,
            contentType,
            BuildAttachmentPayloads(attachmentFiles));

        if (await connection.SendMessageAsync(payload, cancellationToken))
            await messageRepository.MarkSentAsync([entity.Id], cancellationToken);
    }
}
