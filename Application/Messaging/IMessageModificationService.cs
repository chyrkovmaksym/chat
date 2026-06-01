using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Application.Messaging;

public interface IMessageModificationService
{
    Task EditMessageAsync(
        Guid senderId,
        Guid messageId,
        string text,
        MessageContentType? contentType,
        CancellationToken cancellationToken = default);

    Task DeleteMessageAsync(
        Guid senderId,
        Guid messageId,
        CancellationToken cancellationToken = default);
}
