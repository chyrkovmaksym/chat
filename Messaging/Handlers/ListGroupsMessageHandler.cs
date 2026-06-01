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
        var payload = groups.Select(g => new { id = g.Id, name = g.Name, isOwner = g.IsOwner }).ToList();

        await context.Connection.SendEventAsync(
            context.RequestId,
            ServerEvents.GroupsList,
            new { groups = payload },
            context.CancellationToken);
    }
}
