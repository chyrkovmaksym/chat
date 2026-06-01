using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class ListGroupsMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.ListGroups;

    public override async Task HandleAsync(MessageContext context)
    {
        if (await RequireUsernameAsync(context) is null || context.Session.UserId is not { } userId)
            return;

        var groups = await chatService.GetGroupsForUserAsync(userId, context.CancellationToken);
        await context.Connection.SendEventAsync(
            context.RequestId,
            ServerEvents.GroupsList,
            new { groups },
            context.CancellationToken);
    }
}
