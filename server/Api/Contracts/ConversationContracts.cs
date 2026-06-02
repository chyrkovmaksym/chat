namespace ParallelChatServer.Api.Contracts;

public sealed record HistoryMessageDto(
    Guid MessageId,
    string Kind,
    string From,
    Guid FromId,
    string? To,
    Guid? ToId,
    string? Group,
    Guid? GroupId,
    string Text,
    string ContentType,
    IReadOnlyList<HistoryAttachmentDto> Attachments,
    DateTimeOffset SentAt,
    DateTimeOffset? EditedAt = null);

public sealed record HistoryAttachmentDto(
    Guid FileId,
    string FileName,
    string MimeType,
    long Size,
    string Url);

public sealed record MessageHistoryResponse(IReadOnlyList<HistoryMessageDto> Messages);
