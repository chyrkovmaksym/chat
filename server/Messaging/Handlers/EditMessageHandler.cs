using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Enums;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class EditMessageHandler(
    IMessageModificationService modification,
    IContentTypeParser contentTypeParser,
    IOptions<ChatOptions> chatOptions) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.EditMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        if (await RequireUsernameAsync(context) is null || context.Session.UserId is not { } senderId)
            return;

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "messageId", out var messageIdRaw) ||
            !Guid.TryParse(messageIdRaw, out var messageId))
        {
            await context.Connection.SendErrorAsync(
                "Missing or invalid messageId",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "message", out var message))
        {
            await context.Connection.SendErrorAsync(
                "Missing message",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        if (!await MessagePayloadParser.TryValidateMessageTextAsync(context, message, chatOptions))
            return;

        MessageContentType? contentType = null;
        if (JsonPayloadReader.TryGetOptionalString(context.Payload, "contentType", out var contentTypeRaw) &&
            contentTypeRaw is not null)
        {
            if (!contentTypeParser.TryParse(contentTypeRaw, out var parsed, out var contentTypeError))
            {
                await context.Connection.SendErrorAsync(
                    contentTypeError ?? "Invalid contentType",
                    context.CancellationToken,
                    context.RequestId);
                return;
            }

            contentType = parsed;
        }

        try
        {
            await modification.EditMessageAsync(
                senderId,
                messageId,
                message,
                contentType,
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
            new { messageId },
            context.CancellationToken);
    }
}
