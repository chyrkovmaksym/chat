using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class ListGroupsMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.ListGroups;

    public override async Task HandleAsync(MessageContext context)
    {
        var username = await RequireUsernameAsync(context);
        if (username is null)
            return;

        var groups = chatService.GetGroupsForUser(username);
        await context.Connection.SendEventAsync(
            context.RequestId,
            ServerEvents.GroupsList,
            new { groups },
            context.CancellationToken);
    }
}
