using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class MessageAckHandler(IMessageDeliveryService delivery) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.MessageAck;

    public override async Task HandleAsync(MessageContext context)
    {
        if (await RequireUsernameAsync(context) is null || context.Session.UserId is not { } userId)
            return;

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "messageId", out var messageIdRaw) ||
            !Guid.TryParse(messageIdRaw, out var messageId))
        {
            await context.Connection.SendErrorAsync(
                "Missing or invalid messageId",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        var acknowledged = await delivery.AcknowledgeMessageAsync(
            messageId,
            userId,
            context.CancellationToken);

        if (!acknowledged)
        {
            await context.Connection.SendErrorAsync(
                "Message not found or already delivered",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        await context.Connection.SendAckAsync(
            context.RequestId,
            new { messageId },
            context.CancellationToken);
    }
}
