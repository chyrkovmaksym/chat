using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Messaging;

public sealed class MessageDispatcher
{
    private readonly Dictionary<string, IMessageHandler> _handlers;

    public MessageDispatcher(IEnumerable<IMessageHandler> handlers)
    {
        _handlers = handlers.ToDictionary(h => h.Action, StringComparer.Ordinal);
    }

    public async Task DispatchAsync(string action, MessageContext context)
    {
        if (!_handlers.TryGetValue(action, out var handler))
        {
            await context.Connection.SendErrorAsync(
                $"Unknown action: {action}",
                context.CancellationToken);
            return;
        }

        await handler.HandleAsync(context);
    }
}
