using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class JoinGroupMessageHandler : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.JoinGroup;

    public override Task HandleAsync(MessageContext context) =>
        context.Connection.SendErrorAsync(
            "Groups are invite-only. Create a group or ask the owner to add you.",
            context.CancellationToken,
            context.RequestId);
}
