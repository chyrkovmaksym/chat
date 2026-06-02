namespace ParallelChatServer.Domain.Entities;

public sealed class MessageAttachment
{
    public Guid Id { get; set; }
    public Guid MessageId { get; set; }
    public Guid StoredFileId { get; set; }

    public ChatMessage Message { get; set; } = null!;
    public StoredFile StoredFile { get; set; } = null!;
}
