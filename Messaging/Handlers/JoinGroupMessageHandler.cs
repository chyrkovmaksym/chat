using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class JoinGroupMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.JoinGroup;

    public override async Task HandleAsync(MessageContext context)
    {
        var username = await RequireUsernameAsync(context);
        if (username is null || context.Session.UserId is not { } userId)
            return;

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "group", out var groupName))
        {
            await context.Connection.SendErrorAsync(
                "Missing group",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        await chatService.JoinGroupAsync(userId, username, groupName, context.CancellationToken);

        await context.Connection.SendAckAsync(
            context.RequestId,
            new { group = groupName },
            context.CancellationToken);
    }
}
