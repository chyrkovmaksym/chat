using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Configuration;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class GroupMessageHandler(
    IChatService chatService,
    IContentTypeParser contentTypeParser,
    IOptions<ChatOptions> chatOptions) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.GroupMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        var sender = await RequireUsernameAsync(context);
        if (sender is null || context.Session.UserId is not { } senderId)
            return;

        if (!JsonPayloadReader.TryGetRequiredStrings(
                context.Payload,
                "group",
                "message",
                out var groupName,
                out var message))
        {
            await context.Connection.SendErrorAsync(
                "Missing group or message",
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
            await chatService.SendGroupMessageAsync(
                senderId,
                sender,
                groupName,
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
            new { group = groupName },
            context.CancellationToken);
    }
}
