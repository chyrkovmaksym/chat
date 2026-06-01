using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Application.Persistence;

public interface IMessageRepository
{
    Task<ChatMessage> SaveAsync(ChatMessage message, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatMessage>> GetPendingForUserAsync(
        Guid userId,
        int limit,
        CancellationToken cancellationToken = default);

    Task MarkSentAsync(IEnumerable<Guid> messageIds, CancellationToken cancellationToken = default);

    Task<bool> MarkDeliveredAsync(Guid messageId, Guid targetUserId, CancellationToken cancellationToken = default);

    Task TrimPendingOverflowAsync(Guid targetUserId, int maxCount, CancellationToken cancellationToken = default);
}
