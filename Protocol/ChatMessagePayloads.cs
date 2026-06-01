using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Protocol;

public static class ChatMessagePayloads
{
    public static object Private(
        string from,
        string to,
        string text,
        DateTimeOffset sentAt,
        Guid messageId,
        MessageContentType contentType = MessageContentType.TextPlain,
        IReadOnlyList<object>? attachments = null) =>
        BuildPayload("private", from, to, null, text, sentAt, messageId, contentType, attachments);

    public static object Group(
        string group,
        string from,
        string text,
        DateTimeOffset sentAt,
        Guid messageId,
        MessageContentType contentType = MessageContentType.TextPlain,
        IReadOnlyList<object>? attachments = null) =>
        BuildPayload("group", from, null, group, text, sentAt, messageId, contentType, attachments);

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
        string? to,
        string? group,
        string text,
        DateTimeOffset sentAt,
        Guid messageId,
        MessageContentType contentType,
        IReadOnlyList<object>? attachments)
    {
        var contentTypeValue = contentType switch
        {
            MessageContentType.TextMarkdown => "text/markdown",
            _ => "text/plain"
        };

        if (kind == "private")
        {
            return new
            {
                messageId,
                kind,
                from,
                to,
                text,
                contentType = contentTypeValue,
                attachments = attachments ?? Array.Empty<object>(),
                sentAt = sentAt.UtcDateTime
            };
        }

        return new
        {
            messageId,
            kind,
            group,
            from,
            text,
            contentType = contentTypeValue,
            attachments = attachments ?? Array.Empty<object>(),
            sentAt = sentAt.UtcDateTime
        };
    }
}
