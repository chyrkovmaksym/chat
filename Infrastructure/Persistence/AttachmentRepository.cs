using Microsoft.EntityFrameworkCore;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Infrastructure.Persistence;

public sealed class AttachmentRepository(ChatDbContext db) : IAttachmentRepository
{
    public async Task AddAttachmentsAsync(
        Guid messageId,
        IEnumerable<Guid> storedFileIds,
        CancellationToken cancellationToken = default)
    {
        foreach (var fileId in storedFileIds)
        {
            db.MessageAttachments.Add(new MessageAttachment
            {
                Id = Guid.NewGuid(),
                MessageId = messageId,
                StoredFileId = fileId
            });
        }

        await db.SaveChangesAsync(cancellationToken);
    }

    public async Task<IReadOnlyList<AttachmentInfo>> GetForMessagesAsync(
        IEnumerable<Guid> messageIds,
        CancellationToken cancellationToken = default)
    {
        var ids = messageIds.Distinct().ToList();
        if (ids.Count == 0)
            return Array.Empty<AttachmentInfo>();

        return await db.MessageAttachments
            .AsNoTracking()
            .Where(a => ids.Contains(a.MessageId))
            .Select(a => new AttachmentInfo(
                a.MessageId,
                a.StoredFileId,
                a.StoredFile.FileName,
                a.StoredFile.MimeType,
                a.StoredFile.Size))
            .ToListAsync(cancellationToken);
    }
}
