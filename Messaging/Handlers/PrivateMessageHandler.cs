using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class PrivateMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.PrivateMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        var sender = await RequireUsernameAsync(context);
        if (sender is null || context.Session.UserId is not { } senderId)
            return;

        if (!JsonPayloadReader.TryGetRequiredStrings(
                context.Payload,
                "target",
                "message",
                out var target,
                out var message))
        {
            await context.Connection.SendErrorAsync(
                "Missing target or message",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        await chatService.SendPrivateMessageAsync(
            senderId,
            sender,
            target,
            message,
            context.CancellationToken);

        await context.Connection.SendAckAsync(
            context.RequestId,
            new { target },
            context.CancellationToken);
    }
}
