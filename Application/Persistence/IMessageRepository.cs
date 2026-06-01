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

    Task<bool> IsDeliveredToUserAsync(
        Guid messageId,
        Guid targetUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> TrimPendingOverflowAsync(
        Guid targetUserId,
        int maxCount,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatMessage>> GetPrivateHistoryAsync(
        Guid userId,
        Guid peerUserId,
        int limit,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatMessage>> GetGroupHistoryAsync(
        Guid groupId,
        int limit,
        CancellationToken cancellationToken = default);

    Task DeletePrivateConversationAsync(
        Guid userId,
        Guid peerUserId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> RemoveGroupMessageRowsAsync(
        Guid groupId,
        CancellationToken cancellationToken = default);

    Task<ChatMessage?> GetByIdAsync(Guid messageId, CancellationToken cancellationToken = default);

    Task<bool> UpdateContentAsync(
        Guid messageId,
        Guid senderId,
        string content,
        MessageContentType contentType,
        DateTime editedAt,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Guid>> DeleteByIdAsync(
        Guid messageId,
        Guid senderId,
        CancellationToken cancellationToken = default);
}
