using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Protocol;

public static class ChatMessagePayloads
{
    public static object Private(
        string from,
        Guid fromId,
        string to,
        Guid toId,
        string text,
        DateTimeOffset sentAt,
        Guid messageId,
        MessageContentType contentType = MessageContentType.TextPlain,
        IReadOnlyList<object>? attachments = null,
        DateTimeOffset? editedAt = null) =>
        BuildPayload(
            "private",
            from,
            fromId,
            to,
            toId,
            null,
            null,
            text,
            sentAt,
            messageId,
            contentType,
            attachments,
            editedAt);

    public static object Group(
        string group,
        Guid groupId,
        string from,
        Guid fromId,
        string text,
        DateTimeOffset sentAt,
        Guid messageId,
        MessageContentType contentType = MessageContentType.TextPlain,
        IReadOnlyList<object>? attachments = null,
        DateTimeOffset? editedAt = null) =>
        BuildPayload(
            "group",
            from,
            fromId,
            null,
            null,
            group,
            groupId,
            text,
            sentAt,
            messageId,
            contentType,
            attachments,
            editedAt);

    public static object GroupSystem(
        string group,
        Guid groupId,
        string text,
        DateTimeOffset sentAt,
        Guid messageId) =>
        new
        {
            messageId,
            kind = "system",
            group,
            groupId,
            text,
            contentType = "text/plain",
            attachments = Array.Empty<object>(),
            sentAt = sentAt.UtcDateTime
        };

    public static object AttachmentMetadata(Guid fileId, string fileName, string mimeType, long size) =>
        new
        {
            fileId,
            fileName,
            mimeType,
            size,
            url = $"/api/files/{fileId}"
        };

    private static object BuildPayload(
        string kind,
        string from,
        Guid fromId,
        string? to,
        Guid? toId,
        string? group,
        Guid? groupId,
        string text,
        DateTimeOffset sentAt,
        Guid messageId,
        MessageContentType contentType,
        IReadOnlyList<object>? attachments,
        DateTimeOffset? editedAt = null)
    {
        var contentTypeValue = contentType switch
        {
            MessageContentType.TextMarkdown => "text/markdown",
            _ => "text/plain"
        };

        var editedAtUtc = editedAt?.UtcDateTime;

        if (kind == "private")
        {
            return new
            {
                messageId,
                kind,
                from,
                fromId,
                to,
                toId,
                text,
                contentType = contentTypeValue,
                attachments = attachments ?? Array.Empty<object>(),
                sentAt = sentAt.UtcDateTime,
                editedAt = editedAtUtc
            };
        }

        return new
        {
            messageId,
            kind,
            group,
            groupId,
            from,
            fromId,
            text,
            contentType = contentTypeValue,
            attachments = attachments ?? Array.Empty<object>(),
            sentAt = sentAt.UtcDateTime,
            editedAt = editedAtUtc
        };
    }
}
