using Microsoft.EntityFrameworkCore;


using ParallelChatServer.Application.Files;

using ParallelChatServer.Application.Persistence;

using ParallelChatServer.Domain.Entities;

using ParallelChatServer.Domain.Enums;



namespace ParallelChatServer.Infrastructure.Persistence;



public sealed class MessageRepository(ChatDbContext db, IFileStorageService fileStorage)

    : IMessageRepository

{

    public async Task<ChatMessage> SaveAsync(ChatMessage message, CancellationToken cancellationToken = default)

    {

        db.ChatMessages.Add(message);

        await db.SaveChangesAsync(cancellationToken);

        return message;

    }



    public async Task<IReadOnlyList<ChatMessage>> GetPendingForUserAsync(

        Guid userId,

        int limit,

        CancellationToken cancellationToken = default)

    {

        return await db.ChatMessages

            .AsNoTracking()

            .Include(m => m.Sender)

            .Where(m => m.TargetUserId == userId && m.DeliveryStatus == DeliveryStatus.Pending)

            .OrderBy(m => m.CreatedAt)

            .Take(limit)

            .ToListAsync(cancellationToken);

    }



    public async Task MarkSentAsync(IEnumerable<Guid> messageIds, CancellationToken cancellationToken = default)

    {

        var ids = messageIds.ToList();

        if (ids.Count == 0)

            return;



        await db.ChatMessages

            .Where(m => ids.Contains(m.Id) && m.DeliveryStatus == DeliveryStatus.Pending)

            .ExecuteUpdateAsync(

                s => s.SetProperty(m => m.DeliveryStatus, DeliveryStatus.Sent),

                cancellationToken);

    }



    public async Task<bool> MarkDeliveredAsync(

        Guid messageId,

        Guid targetUserId,

        CancellationToken cancellationToken = default)

    {

        var updated = await db.ChatMessages

            .Where(m => m.Id == messageId &&

                        m.TargetUserId == targetUserId &&

                        (m.DeliveryStatus == DeliveryStatus.Pending || m.DeliveryStatus == DeliveryStatus.Sent))

            .ExecuteUpdateAsync(

                s => s.SetProperty(m => m.DeliveryStatus, DeliveryStatus.Delivered),

                cancellationToken);



        return updated > 0;

    }



    public Task<bool> IsDeliveredToUserAsync(

        Guid messageId,

        Guid targetUserId,

        CancellationToken cancellationToken = default) =>

        db.ChatMessages.AnyAsync(

            m => m.Id == messageId &&

                 m.TargetUserId == targetUserId &&

                 m.DeliveryStatus == DeliveryStatus.Delivered,

            cancellationToken);



    public async Task<IReadOnlyList<Guid>> TrimPendingOverflowAsync(

        Guid targetUserId,

        int maxCount,

        CancellationToken cancellationToken = default)

    {

        var pendingIds = await db.ChatMessages

            .Where(m => m.TargetUserId == targetUserId && m.DeliveryStatus == DeliveryStatus.Pending)

            .OrderByDescending(m => m.CreatedAt)

            .Select(m => m.Id)

            .ToListAsync(cancellationToken);



        if (pendingIds.Count <= maxCount)

            return Array.Empty<Guid>();



        var toDrop = pendingIds.Skip(maxCount).ToList();

        await db.ChatMessages

            .Where(m => toDrop.Contains(m.Id))

            .ExecuteUpdateAsync(

                s => s.SetProperty(m => m.DeliveryStatus, DeliveryStatus.Dropped),

                cancellationToken);



        return toDrop;

    }



    public async Task<IReadOnlyList<ChatMessage>> GetPrivateHistoryAsync(

        Guid userId,

        Guid peerUserId,

        int limit,

        CancellationToken cancellationToken = default)

    {

        return await db.ChatMessages

            .AsNoTracking()

            .Include(m => m.Sender)

            .Where(m => m.GroupId == null &&

                        ((m.SenderId == userId && m.TargetUserId == peerUserId) ||

                         (m.SenderId == peerUserId && m.TargetUserId == userId)))

            .OrderBy(m => m.CreatedAt)

            .Take(limit)

            .ToListAsync(cancellationToken);

    }



    public async Task<IReadOnlyList<ChatMessage>> GetGroupHistoryAsync(

        Guid groupId,

        int limit,

        CancellationToken cancellationToken = default)

    {

        return await db.ChatMessages

            .AsNoTracking()

            .Include(m => m.Sender)

            .Include(m => m.Group)

            .Where(m => m.GroupId == groupId)

            .OrderBy(m => m.CreatedAt)

            .Take(limit)

            .ToListAsync(cancellationToken);

    }



    public async Task DeletePrivateConversationAsync(

        Guid userId,

        Guid peerUserId,

        CancellationToken cancellationToken = default)

    {

        var messageIds = await db.ChatMessages

            .Where(m => m.GroupId == null &&

                        ((m.SenderId == userId && m.TargetUserId == peerUserId) ||

                         (m.SenderId == peerUserId && m.TargetUserId == userId)))

            .Select(m => m.Id)

            .ToListAsync(cancellationToken);



        if (messageIds.Count == 0)

            return;



        var fileIds = await db.MessageAttachments

            .Where(a => messageIds.Contains(a.MessageId))

            .Select(a => a.StoredFileId)

            .Distinct()

            .ToListAsync(cancellationToken);



        await ExecuteInTransactionAsync(async () =>

        {

            await db.MessageAttachments

                .Where(a => messageIds.Contains(a.MessageId))

                .ExecuteDeleteAsync(cancellationToken);



            await db.ChatMessages

                .Where(m => messageIds.Contains(m.Id))

                .ExecuteDeleteAsync(cancellationToken);

        }, cancellationToken);



        await fileStorage.DeleteUnreferencedAsync(fileIds, cancellationToken);

    }



    public async Task<IReadOnlyList<Guid>> RemoveGroupMessageRowsAsync(

        Guid groupId,

        CancellationToken cancellationToken = default)

    {

        var messageIds = await db.ChatMessages

            .Where(m => m.GroupId == groupId)

            .Select(m => m.Id)

            .ToListAsync(cancellationToken);



        if (messageIds.Count == 0)

            return Array.Empty<Guid>();



        var fileIds = await db.MessageAttachments

            .Where(a => messageIds.Contains(a.MessageId))

            .Select(a => a.StoredFileId)

            .Distinct()

            .ToListAsync(cancellationToken);



        await db.MessageAttachments

            .Where(a => messageIds.Contains(a.MessageId))

            .ExecuteDeleteAsync(cancellationToken);



        await db.ChatMessages

            .Where(m => m.GroupId == groupId)

            .ExecuteDeleteAsync(cancellationToken);



        return fileIds;

    }



    public async Task<ChatMessage?> GetByIdAsync(

        Guid messageId,

        CancellationToken cancellationToken = default) =>

        await db.ChatMessages

            .AsNoTracking()

            .Include(m => m.Sender)

            .Include(m => m.Group)

            .Include(m => m.TargetUser)

            .FirstOrDefaultAsync(m => m.Id == messageId, cancellationToken);



    public async Task<bool> UpdateContentAsync(

        Guid messageId,

        Guid senderId,

        string content,

        MessageContentType contentType,

        DateTime editedAt,

        CancellationToken cancellationToken = default)

    {

        var updated = await db.ChatMessages

            .Where(m => m.Id == messageId && m.SenderId == senderId)

            .ExecuteUpdateAsync(

                s => s

                    .SetProperty(m => m.Content, content)

                    .SetProperty(m => m.ContentType, contentType)

                    .SetProperty(m => m.EditedAt, editedAt),

                cancellationToken);



        return updated > 0;

    }



    public async Task<IReadOnlyList<Guid>> DeleteByIdAsync(

        Guid messageId,

        Guid senderId,

        CancellationToken cancellationToken = default)

    {

        var fileIds = await db.MessageAttachments

            .Where(a => a.MessageId == messageId)

            .Select(a => a.StoredFileId)

            .Distinct()

            .ToListAsync(cancellationToken);



        await ExecuteInTransactionAsync(async () =>

        {

            await db.MessageAttachments

                .Where(a => a.MessageId == messageId)

                .ExecuteDeleteAsync(cancellationToken);



            var deleted = await db.ChatMessages

                .Where(m => m.Id == messageId && m.SenderId == senderId)

                .ExecuteDeleteAsync(cancellationToken);



            if (deleted == 0)

                throw new InvalidOperationException("Message not found.");

        }, cancellationToken);



        return fileIds;

    }



    private async Task ExecuteInTransactionAsync(

        Func<Task> action,

        CancellationToken cancellationToken)

    {

        if (db.Database.CurrentTransaction is not null)

        {

            await action();

            return;

        }



        await using var tx = await db.Database.BeginTransactionAsync(cancellationToken);

        try

        {

            await action();

            await tx.CommitAsync(cancellationToken);

        }

        catch

        {

            await tx.RollbackAsync(cancellationToken);

            throw;

        }

    }

}


