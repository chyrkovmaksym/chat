namespace ParallelChatServer.Domain.Entities;

public sealed class StoredFile
{
    public Guid Id { get; set; }
    public Guid OwnerUserId { get; set; }
    public required string FileName { get; set; }
    public required string MimeType { get; set; }
    public long Size { get; set; }
    public required string StorageKey { get; set; }
    public DateTime CreatedAt { get; set; }

    public User Owner { get; set; } = null!;
    public ICollection<MessageAttachment> MessageAttachments { get; set; } = [];
}
