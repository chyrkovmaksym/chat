using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class JoinGroupMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.JoinGroup;

    public override async Task HandleAsync(MessageContext context)
    {
        var username = await RequireUsernameAsync(context);
        if (username is null)
            return;

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "group", out var groupName))
        {
            await context.Connection.SendErrorAsync("Missing group", context.CancellationToken);
            return;
        }

        chatService.JoinGroup(username, groupName);
    }
}
