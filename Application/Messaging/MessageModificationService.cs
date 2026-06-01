using ParallelChatServer.Application.Files;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Domain.Enums;
using ParallelChatServer.Infrastructure;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Application.Messaging;

public sealed class MessageModificationService(
    IMessageRepository messageRepository,
    IAttachmentRepository attachmentRepository,
    IGroupRepository groupRepository,
    IFileStorageService fileStorage,
    IConnectionRegistry registry) : IMessageModificationService
{
    public async Task EditMessageAsync(
        Guid senderId,
        Guid messageId,
        string text,
        MessageContentType? contentType,
        CancellationToken cancellationToken = default)
    {
        var message = await messageRepository.GetByIdAsync(messageId, cancellationToken);
        EnsureModifiable(message, senderId);
        await EnsureGroupMemberIfNeededAsync(message!, senderId, cancellationToken);

        var resolvedContentType = contentType ?? message!.ContentType;
        var editedAt = DateTime.UtcNow;
        if (!await messageRepository.UpdateContentAsync(
                messageId,
                senderId,
                text,
                resolvedContentType,
                editedAt,
                cancellationToken))
        {
            throw new InvalidOperationException("Message not found.");
        }

        var sentAt = new DateTimeOffset(message!.CreatedAt, TimeSpan.Zero);
        var editedAtOffset = new DateTimeOffset(editedAt, TimeSpan.Zero);
        var attachments = await attachmentRepository.GetForMessagesAsync([messageId], cancellationToken);
        var attachmentPayload = BuildAttachmentPayloads(attachments);

        if (message.GroupId is not null)
        {
            var group = message.Group
                ?? throw new InvalidOperationException("Group not found.");
            var payload = ChatMessagePayloads.Group(
                group.Name,
                group.Id,
                message.Sender.Username,
                message.SenderId,
                text,
                sentAt,
                messageId,
                resolvedContentType,
                attachmentPayload,
                editedAtOffset);

            await BroadcastGroupMessageAsync(group.Id, payload, cancellationToken);
            return;
        }

        var target = message.TargetUser
            ?? throw new InvalidOperationException("Message target not found.");
        var payloadPrivate = ChatMessagePayloads.Private(
            message.Sender.Username,
            message.SenderId,
            target.Username,
            target.Id,
            text,
            sentAt,
            messageId,
            resolvedContentType,
            attachmentPayload,
            editedAtOffset);

        await BroadcastPrivateMessageAsync(
            payloadPrivate,
            message.Sender.Username,
            target.Username,
            cancellationToken);
    }

    public async Task DeleteMessageAsync(
        Guid senderId,
        Guid messageId,
        CancellationToken cancellationToken = default)
    {
        var message = await messageRepository.GetByIdAsync(messageId, cancellationToken);
        EnsureModifiable(message, senderId);
        await EnsureGroupMemberIfNeededAsync(message!, senderId, cancellationToken);

        var fileIds = await messageRepository.DeleteByIdAsync(messageId, senderId, cancellationToken);
        await fileStorage.DeleteUnreferencedAsync(fileIds, cancellationToken);

        var deletedPayload = BuildDeletedPayload(message!);
        if (message!.GroupId is not null)
        {
            await BroadcastGroupEventAsync(
                message.GroupId.Value,
                ServerEvents.MessageDeleted,
                deletedPayload,
                cancellationToken);
            return;
        }

        var target = message.TargetUser
            ?? throw new InvalidOperationException("Message target not found.");
        await BroadcastPrivateEventAsync(
            ServerEvents.MessageDeleted,
            deletedPayload,
            message.Sender.Username,
            target.Username,
            cancellationToken);
    }

    private static void EnsureModifiable(ChatMessage? message, Guid senderId)
    {
        if (message is null)
            throw new InvalidOperationException("Message not found.");

        if (message.SenderId != senderId)
            throw new InvalidOperationException("Only the sender can modify this message.");

        if (message.ContentType == MessageContentType.System)
            throw new InvalidOperationException("System messages cannot be modified.");
    }

    private async Task EnsureGroupMemberIfNeededAsync(
        ChatMessage message,
        Guid senderId,
        CancellationToken cancellationToken)
    {
        if (message.GroupId is not { } groupId)
            return;

        if (!await groupRepository.IsMemberAsync(groupId, senderId, cancellationToken))
            throw new InvalidOperationException("You are not a member of this group.");
    }

    private static object BuildDeletedPayload(ChatMessage message)
    {
        if (message.GroupId is not null)
        {
            return new
            {
                messageId = message.Id,
                kind = "group",
                group = message.Group?.Name,
                groupId = message.GroupId,
                from = message.Sender.Username,
                fromId = message.SenderId
            };
        }

        return new
        {
            messageId = message.Id,
            kind = "private",
            from = message.Sender.Username,
            fromId = message.SenderId,
            to = message.TargetUser?.Username,
            toId = message.TargetUserId
        };
    }

    private static IReadOnlyList<object> BuildAttachmentPayloads(
        IReadOnlyList<AttachmentInfo> attachments) =>
        attachments
            .Select(a => ChatMessagePayloads.AttachmentMetadata(
                a.FileId,
                a.FileName,
                a.MimeType,
                a.Size))
            .Cast<object>()
            .ToList();

    private async Task BroadcastGroupMessageAsync(
        Guid groupId,
        object payload,
        CancellationToken cancellationToken)
    {
        var members = await groupRepository.GetMemberUsernamesAsync(groupId, cancellationToken);
        var tasks = new List<Task>();
        foreach (var member in members)
        {
            if (!registry.TryGetConnection(member, out var connection))
                continue;

            tasks.Add(connection.SendMessageAsync(payload, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    private async Task BroadcastPrivateMessageAsync(
        object payload,
        string senderUsername,
        string targetUsername,
        CancellationToken cancellationToken)
    {
        var tasks = new List<Task>();
        if (registry.TryGetConnection(targetUsername, out var targetConnection))
            tasks.Add(targetConnection.SendMessageAsync(payload, cancellationToken));

        if (registry.TryGetConnection(senderUsername, out var senderConnection))
            tasks.Add(senderConnection.SendMessageAsync(payload, cancellationToken));

        await Task.WhenAll(tasks);
    }

    private async Task BroadcastGroupEventAsync(
        Guid groupId,
        string eventName,
        object data,
        CancellationToken cancellationToken)
    {
        var members = await groupRepository.GetMemberUsernamesAsync(groupId, cancellationToken);
        var tasks = new List<Task>();
        foreach (var member in members)
        {
            if (!registry.TryGetConnection(member, out var connection))
                continue;

            tasks.Add(connection.SendEventAsync(null, eventName, data, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    private async Task BroadcastPrivateEventAsync(
        string eventName,
        object data,
        string senderUsername,
        string targetUsername,
        CancellationToken cancellationToken)
    {
        var tasks = new List<Task>();
        if (registry.TryGetConnection(targetUsername, out var targetConnection))
            tasks.Add(targetConnection.SendEventAsync(null, eventName, data, cancellationToken));

        if (registry.TryGetConnection(senderUsername, out var senderConnection))
            tasks.Add(senderConnection.SendEventAsync(null, eventName, data, cancellationToken));

        await Task.WhenAll(tasks);
    }
}
