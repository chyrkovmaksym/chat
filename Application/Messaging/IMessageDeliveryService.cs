using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Application.Messaging;

public interface IMessageDeliveryService
{
    Task SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string targetUsername,
        string message,
        CancellationToken cancellationToken = default);

    Task SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        CancellationToken cancellationToken = default);

    Task FlushPendingAsync(
        Guid userId,
        string username,
        ClientConnection connection,
        CancellationToken cancellationToken = default);

    Task<bool> AcknowledgeMessageAsync(
        Guid messageId,
        Guid userId,
        CancellationToken cancellationToken = default);
}
