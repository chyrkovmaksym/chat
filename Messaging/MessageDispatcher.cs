using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Messaging;

public sealed class MessageDispatcher(
    IEnumerable<IMessageHandler> handlers,
    ILogger<MessageDispatcher> logger)
{
    private readonly Dictionary<string, IMessageHandler> _handlers =
        handlers.ToDictionary(h => h.Action, StringComparer.Ordinal);

    public async Task DispatchAsync(string action, MessageContext context)
    {
        if (!_handlers.TryGetValue(action, out var handler))
        {
            logger.LogDebug("Unknown action: {Action}", action);
            await context.Connection.SendErrorAsync(
                $"Unknown action: {action}",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        await handler.HandleAsync(context);
    }
}
