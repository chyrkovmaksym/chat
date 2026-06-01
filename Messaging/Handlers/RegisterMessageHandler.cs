using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class RegisterMessageHandler(IChatService chatService) : IMessageHandler
{
    public string Action => ChatActions.Register;

    public async Task HandleAsync(MessageContext context)
    {
        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "username", out var username))
        {
            await context.Connection.SendErrorAsync("Missing username", context.CancellationToken);
            return;
        }

        if (!chatService.IsValidUsername(username, out var normalizedUsername))
        {
            await context.Connection.SendErrorAsync("Invalid username", context.CancellationToken);
            return;
        }

        context.Session.Username = await chatService.RegisterUserAsync(
            normalizedUsername!,
            context.Connection,
            context.CancellationToken);
    }
}
