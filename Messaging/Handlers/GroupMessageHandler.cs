using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class GroupMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.GroupMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        var sender = await RequireUsernameAsync(context);
        if (sender is null || context.Session.UserId is not { } senderId)
            return;

        if (!JsonPayloadReader.TryGetRequiredStrings(
                context.Payload,
                "group",
                "message",
                out var groupName,
                out var message))
        {
            await context.Connection.SendErrorAsync(
                "Missing group or message",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        await chatService.SendGroupMessageAsync(
            senderId,
            sender,
            groupName,
            message,
            context.CancellationToken);

        await context.Connection.SendAckAsync(
            context.RequestId,
            new { group = groupName },
            context.CancellationToken);
    }
}
