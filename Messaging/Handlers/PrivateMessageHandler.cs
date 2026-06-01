using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Configuration;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class PrivateMessageHandler(
    IChatService chatService,
    IContentTypeParser contentTypeParser,
    IOptions<ChatOptions> chatOptions) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.PrivateMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        var sender = await RequireUsernameAsync(context);
        if (sender is null || context.Session.UserId is not { } senderId)
            return;

        if (!JsonPayloadReader.TryGetRequiredStrings(
                context.Payload,
                "target",
                "message",
                out var target,
                out var message))
        {
            await context.Connection.SendErrorAsync(
                "Missing target or message",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        if (!await MessagePayloadParser.TryValidateMessageTextAsync(context, message, chatOptions))
            return;

        var sendOptions = await MessagePayloadParser.TryParseSendOptionsAsync(
            context,
            contentTypeParser,
            chatOptions);
        if (sendOptions is null)
            return;

        try
        {
            await chatService.SendPrivateMessageAsync(
                senderId,
                sender,
                target,
                message,
                sendOptions,
                context.CancellationToken);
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
            new { target },
            context.CancellationToken);
    }
}
