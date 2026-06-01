using System.Security.Claims;
using Microsoft.Extensions.Options;
using ParallelChatServer.Api.Contracts;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Domain.Enums;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Api;

public static class ConversationEndpoints
{
    public static void MapConversationEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/conversations").RequireAuthorization();

        group.MapGet("/private/{userId:guid}/messages", GetPrivateHistoryAsync);
        group.MapDelete("/private/{userId:guid}", DeletePrivateConversationAsync);
        group.MapGet("/groups/{groupId:guid}/messages", GetGroupHistoryAsync);
    }

    private static async Task<IResult> DeletePrivateConversationAsync(
        Guid userId,
        ClaimsPrincipal user,
        IChatService chatService,
        CancellationToken cancellationToken)
    {
        var meId = user.GetUserId();
        var me = user.GetUsername();
        if (meId is null || me is null)
            return Results.Unauthorized();

        try
        {
            await chatService.DeletePrivateConversationAsync(
                meId.Value,
                me,
                userId,
                cancellationToken);
            return Results.NoContent();
        }
        catch (InvalidOperationException)
        {
            return Results.NotFound();
        }
    }

    private static async Task<IResult> GetPrivateHistoryAsync(
        Guid userId,
        ClaimsPrincipal user,
        IUserLookup userLookup,
        IMessageRepository messageRepository,
        IAttachmentRepository attachmentRepository,
        IOptions<ChatOptions> chatOptions,
        int? limit,
        CancellationToken cancellationToken)
    {
        var currentUserId = user.GetUserId();
        if (currentUserId is null)
            return Results.Unauthorized();

        var peer = await userLookup.GetByIdAsync(userId, cancellationToken);
        if (peer is null)
            return Results.NotFound();

        var take = Math.Clamp(limit ?? chatOptions.Value.HistoryLimit, 1, 500);
        var messages = await messageRepository.GetPrivateHistoryAsync(
            currentUserId.Value,
            peer.Id,
            take,
            cancellationToken);

        var me = await userLookup.GetByIdAsync(currentUserId.Value, cancellationToken);
        if (me is null)
            return Results.Unauthorized();

        var dtos = await MapHistoryAsync(
            messages,
            attachmentRepository,
            currentUserId: currentUserId.Value,
            peerUserId: peer.Id,
            peerUsername: peer.Username,
            currentUsername: me.Username,
            cancellationToken);
        return Results.Json(new MessageHistoryResponse(dtos));
    }

    private static async Task<IResult> GetGroupHistoryAsync(
        Guid groupId,
        ClaimsPrincipal user,
        IUserLookup userLookup,
        IGroupRepository groupRepository,
        IMessageRepository messageRepository,
        IAttachmentRepository attachmentRepository,
        IOptions<ChatOptions> chatOptions,
        int? limit,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (userId is null)
            return Results.Unauthorized();

        var group = await groupRepository.GetByIdAsync(groupId, cancellationToken);
        if (group is null)
            return Results.NotFound();

        if (!await groupRepository.IsMemberAsync(group.Id, userId.Value, cancellationToken))
            return Results.Forbid();

        var take = Math.Clamp(limit ?? chatOptions.Value.HistoryLimit, 1, 500);
        var messages = await messageRepository.GetGroupHistoryAsync(
            group.Id,
            take,
            cancellationToken);

        var dtos = await MapHistoryAsync(
            messages,
            attachmentRepository,
            currentUserId: userId.Value,
            peerUserId: null,
            peerUsername: null,
            currentUsername: null,
            cancellationToken);
        return Results.Json(new MessageHistoryResponse(dtos));
    }

    private static async Task<IReadOnlyList<HistoryMessageDto>> MapHistoryAsync(
        IReadOnlyList<ChatMessage> messages,
        IAttachmentRepository attachmentRepository,
        Guid currentUserId,
        Guid? peerUserId,
        string? peerUsername,
        string? currentUsername,
        CancellationToken cancellationToken)
    {
        if (messages.Count == 0)
            return Array.Empty<HistoryMessageDto>();

        var messageIds = messages.Select(m => m.Id).ToList();
        var attachments = await attachmentRepository.GetForMessagesAsync(messageIds, cancellationToken);
        var attachmentsByMessage = attachments
            .GroupBy(a => a.MessageId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var result = new List<HistoryMessageDto>(messages.Count);
        foreach (var msg in messages)
        {
            attachmentsByMessage.TryGetValue(msg.Id, out var msgAttachments);
            var attachmentDtos = (msgAttachments ?? [])
                .Select(a => new HistoryAttachmentDto(
                    a.FileId,
                    a.FileName,
                    a.MimeType,
                    a.Size,
                    $"/api/files/{a.FileId}"))
                .ToList();

            var contentType = msg.ContentType switch
            {
                MessageContentType.TextMarkdown => "text/markdown",
                MessageContentType.System => "text/plain",
                _ => "text/plain"
            };

            var sentAt = new DateTimeOffset(msg.CreatedAt, TimeSpan.Zero);
            var editedAt = msg.EditedAt is { } edited
                ? new DateTimeOffset(edited, TimeSpan.Zero)
                : (DateTimeOffset?)null;

            if (msg.GroupId is not null)
            {
                if (msg.ContentType == MessageContentType.System)
                {
                    result.Add(new HistoryMessageDto(
                        msg.Id,
                        "system",
                        string.Empty,
                        msg.SenderId,
                        null,
                        null,
                        msg.Group?.Name,
                        msg.GroupId,
                        msg.Content,
                        contentType,
                        attachmentDtos,
                        sentAt,
                        editedAt));
                }
                else
                {
                    result.Add(new HistoryMessageDto(
                        msg.Id,
                        "group",
                        msg.Sender.Username,
                        msg.SenderId,
                        null,
                        null,
                        msg.Group?.Name,
                        msg.GroupId,
                        msg.Content,
                        contentType,
                        attachmentDtos,
                        sentAt,
                        editedAt));
                }

                continue;
            }

            var to = msg.SenderId == peerUserId
                ? currentUsername
                : peerUsername;
            var toId = msg.SenderId == peerUserId
                ? currentUserId
                : peerUserId;

            result.Add(new HistoryMessageDto(
                msg.Id,
                "private",
                msg.Sender.Username,
                msg.SenderId,
                to,
                toId,
                null,
                null,
                msg.Content,
                contentType,
                attachmentDtos,
                sentAt,
                editedAt));
        }

        return result;
    }
}
