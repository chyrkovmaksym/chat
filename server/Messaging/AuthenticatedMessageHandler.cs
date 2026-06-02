namespace ParallelChatServer.Messaging;

public abstract class AuthenticatedMessageHandler : IMessageHandler
{
    public abstract string Action { get; }

    public abstract Task HandleAsync(MessageContext context);

    protected static async Task<string?> RequireUsernameAsync(MessageContext context)
    {
        if (context.Session.IsAuthenticated && context.Session.Username is { } username)
            return username;

        await context.Connection.SendErrorAsync(
            "Not authenticated",
            context.CancellationToken,
            context.RequestId);
        return null;
    }
}
