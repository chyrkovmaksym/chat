using Microsoft.EntityFrameworkCore;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Infrastructure.Persistence;

public sealed class MessageRepository(ChatDbContext db) : IMessageRepository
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

    public async Task TrimPendingOverflowAsync(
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
            return;

        var toRemove = pendingIds.Skip(maxCount).ToList();
        await db.ChatMessages
            .Where(m => toRemove.Contains(m.Id))
            .ExecuteDeleteAsync(cancellationToken);
    }
}
