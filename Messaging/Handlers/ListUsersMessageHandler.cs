using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class ListUsersMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.ListUsers;

    public override async Task HandleAsync(MessageContext context)
    {
        if (await RequireUsernameAsync(context) is null)
            return;

        var users = chatService.GetOnlineUsernames();
        await context.Connection.SendEventAsync(
            context.RequestId,
            ServerEvents.UsersList,
            new { users },
            context.CancellationToken);
    }
}
