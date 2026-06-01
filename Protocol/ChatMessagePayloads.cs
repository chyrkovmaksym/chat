namespace ParallelChatServer.Protocol;

public static class ChatMessagePayloads
{
    public static object Private(
        string from,
        string to,
        string text,
        DateTimeOffset sentAt,
        Guid messageId) =>
        new
        {
            messageId,
            kind = "private",
            from,
            to,
            text,
            sentAt = sentAt.UtcDateTime
        };

    public static object Group(
        string group,
        string from,
        string text,
        DateTimeOffset sentAt,
        Guid messageId) =>
        new
        {
            messageId,
            kind = "group",
            group,
            from,
            text,
            sentAt = sentAt.UtcDateTime
        };
}
