using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class LeaveGroupMessageHandler(
    IChatService chatService,
    IGroupRepository groupRepository) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.LeaveGroup;

    public override async Task HandleAsync(MessageContext context)
    {
        var username = await RequireUsernameAsync(context);
        if (username is null || context.Session.UserId is not { } userId)
            return;

        string? groupName = null;
        if (JsonPayloadReader.TryGetOptionalGuid(context.Payload, "groupId", out var groupId) &&
            groupId is { } gid)
        {
            var group = await groupRepository.GetByIdAsync(gid, context.CancellationToken);
            if (group is null)
            {
                await context.Connection.SendErrorAsync(
                    "Group not found",
                    context.CancellationToken,
                    context.RequestId);
                return;
            }

            groupName = group.Name;
        }
        else if (JsonPayloadReader.TryGetRequiredString(context.Payload, "group", out var name))
        {
            groupName = name;
        }
        else
        {
            await context.Connection.SendErrorAsync(
                "Missing groupId or group",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        try
        {
            await chatService.LeaveGroupAsync(userId, username, groupName, context.CancellationToken);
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
            new { group = groupName },
            context.CancellationToken);
    }
}
