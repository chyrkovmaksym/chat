using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class PingMessageHandler : IMessageHandler
{
    public string Action => ChatActions.Ping;

    public Task HandleAsync(MessageContext context) =>
        context.Connection.SendAckAsync(context.RequestId, new { }, context.CancellationToken);
}
