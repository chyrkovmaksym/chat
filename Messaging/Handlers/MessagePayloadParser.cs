using System.Text;
using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Configuration;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.Messaging.Handlers;

internal static class MessagePayloadParser
{
    public static async Task<MessageSendOptions?> TryParseSendOptionsAsync(
        MessageContext context,
        IContentTypeParser contentTypeParser,
        IOptions<ChatOptions> chatOptions)
    {
        if (!JsonPayloadReader.TryGetOptionalString(context.Payload, "contentType", out var contentTypeRaw))
        {
            await context.Connection.SendErrorAsync(
                "Invalid contentType",
                context.CancellationToken,
                context.RequestId);
            return null;
        }

        if (!contentTypeParser.TryParse(contentTypeRaw, out var contentType, out var contentTypeError))
        {
            await context.Connection.SendErrorAsync(
                contentTypeError ?? "Invalid contentType",
                context.CancellationToken,
                context.RequestId);
            return null;
        }

        if (!JsonPayloadReader.TryGetGuidArray(context.Payload, "attachmentIds", out var attachmentIds))
        {
            await context.Connection.SendErrorAsync(
                "Invalid attachmentIds",
                context.CancellationToken,
                context.RequestId);
            return null;
        }

        return new MessageSendOptions
        {
            ContentType = contentType,
            AttachmentIds = attachmentIds
        };
    }

    public static async Task<bool> TryValidateMessageTextAsync(
        MessageContext context,
        string message,
        IOptions<ChatOptions> chatOptions)
    {
        if (Encoding.UTF8.GetByteCount(message) > chatOptions.Value.MaxMessageBytes)
        {
            await context.Connection.SendErrorAsync(
                $"Message exceeds maximum size of {chatOptions.Value.MaxMessageBytes} bytes",
                context.CancellationToken,
                context.RequestId);
            return false;
        }

        return true;
    }
}
