namespace ParallelChatServer.Application.Persistence;

public interface IAttachmentRepository
{
    Task AddAttachmentsAsync(
        Guid messageId,
        IEnumerable<Guid> storedFileIds,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<AttachmentInfo>> GetForMessagesAsync(
        IEnumerable<Guid> messageIds,
        CancellationToken cancellationToken = default);
}

public sealed record AttachmentInfo(
    Guid MessageId,
    Guid FileId,
    string FileName,
    string MimeType,
    long Size);
