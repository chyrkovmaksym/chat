using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class DeleteMessageHandler(IMessageModificationService modification) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.DeleteMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        if (await RequireUsernameAsync(context) is null || context.Session.UserId is not { } senderId)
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

        try
        {
            await modification.DeleteMessageAsync(
                senderId,
                messageId,
                context.CancellationToken);
        }
        catch (InvalidOperationException ex)
        {
            await context.Connection.SendErrorAsync(
                ex.Message,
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
