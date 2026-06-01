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
    IEventLogService eventLog,
    ILogger<MessageDeliveryService> logger) : IMessageDeliveryService
{
    public async Task SendPrivateMessageAsync(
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
            return;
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

        await messageRepository.TrimPendingOverflowAsync(
            target.Id,
            options.Value.MaxOfflineMessagesPerUser,
            cancellationToken);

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

        if (registry.TryGetConnection(targetUsername, out var connection))
        {
            await PushPrivateMessageAsync(
                entity,
                targetUsername,
                senderUsername,
                message,
                sentAt,
                sendOptions.ContentType,
                attachmentFiles,
                connection,
                cancellationToken);
        }
    }

    public async Task SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions sendOptions,
        CancellationToken cancellationToken = default)
    {
        var group = await groupRepository.GetByNameAsync(groupName, cancellationToken);
        if (group is null)
            return;

        if (!await groupRepository.IsMemberAsync(group.Id, senderId, cancellationToken))
            return;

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
            senderUsername,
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
                username,
                msg.Content,
                sentAt,
                msg.Id,
                msg.ContentType,
                attachmentPayload);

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
        string targetUsername,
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
            targetUsername,
            message,
            sentAt,
            entity.Id,
            contentType,
            BuildAttachmentPayloads(attachmentFiles));

        await connection.SendMessageAsync(payload, cancellationToken);
        await messageRepository.MarkSentAsync([entity.Id], cancellationToken);
    }
}
