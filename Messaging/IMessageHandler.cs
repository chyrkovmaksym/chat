namespace ParallelChatServer.Messaging;

public interface IMessageHandler
{
    string Action { get; }
    Task HandleAsync(MessageContext context);
}
