using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class AddGroupMemberMessageHandler(IChatService chatService) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.AddGroupMember;

    public override async Task HandleAsync(MessageContext context)
    {
        var username = await RequireUsernameAsync(context);
        if (username is null || context.Session.UserId is not { } userId)
            return;

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "group", out var groupName) ||
            !JsonPayloadReader.TryGetRequiredString(context.Payload, "username", out var targetUsername))
        {
            await context.Connection.SendErrorAsync(
                "Missing group or username",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        try
        {
            await chatService.AddGroupMemberAsync(
                userId,
                username,
                groupName,
                targetUsername,
                context.CancellationToken);

            await context.Connection.SendAckAsync(
                context.RequestId,
                new { group = groupName, username = targetUsername },
                context.CancellationToken);
        }
        catch (UnauthorizedAccessException)
        {
            await context.Connection.SendErrorAsync(
                "Only the group owner can add members",
                context.CancellationToken,
                context.RequestId);
        }
        catch (InvalidOperationException ex)
        {
            await context.Connection.SendErrorAsync(
                ex.Message,
                context.CancellationToken,
                context.RequestId);
        }
    }
}
