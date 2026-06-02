using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Application.Messaging;

public interface IMessageDeliveryService
{
    Task<Guid> SendPrivateMessageAsync(
        Guid senderId,
        string senderUsername,
        string targetUsername,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken = default);

    Task<Guid> SendGroupMessageAsync(
        Guid senderId,
        string senderUsername,
        string groupName,
        string message,
        MessageSendOptions options,
        CancellationToken cancellationToken = default);

    Task<Guid> PostGroupSystemMessageAsync(
        Guid groupId,
        string groupName,
        Guid actorUserId,
        string text,
        string? excludeUsername = null,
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
