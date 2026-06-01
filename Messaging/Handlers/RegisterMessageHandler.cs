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
            await context.Connection.SendErrorAsync(
                "Missing username",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        if (!chatService.IsValidUsername(username, out var normalizedUsername))
        {
            await context.Connection.SendErrorAsync(
                "Invalid username",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        context.Session.Username = await chatService.RegisterUserAsync(
            normalizedUsername!,
            context.Connection,
            context.CancellationToken);

        await context.Connection.SendAckAsync(
            context.RequestId,
            new { username = context.Session.Username },
            context.CancellationToken);
    }
}
