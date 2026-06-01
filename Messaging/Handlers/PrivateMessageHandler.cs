using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Auth;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Configuration;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class PrivateMessageHandler(
    IChatService chatService,
    IUserLookup userLookup,
    IUsernameValidator usernameValidator,
    IContentTypeParser contentTypeParser,
    IOptions<ChatOptions> chatOptions) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.PrivateMessage;

    public override async Task HandleAsync(MessageContext context)
    {
        var sender = await RequireUsernameAsync(context);
        if (sender is null || context.Session.UserId is not { } senderId)
            return;

        if (!JsonPayloadReader.TryGetRequiredString(context.Payload, "message", out var message))
        {
            await context.Connection.SendErrorAsync(
                "Missing message",
                context.CancellationToken,
                context.RequestId);
            return;
        }

        string? targetUsername = null;
        if (JsonPayloadReader.TryGetOptionalGuid(context.Payload, "targetUserId", out var targetUserId) &&
            targetUserId is { } peerId)
        {
            var peer = await userLookup.GetByIdAsync(peerId, context.CancellationToken);
            if (peer is null)
            {
                await context.Connection.SendErrorAsync(
                    "Target user not found",
                    context.CancellationToken,
                    context.RequestId);
                return;
            }

            targetUsername = peer.Username;
        }
        else if (JsonPayloadReader.TryGetRequiredString(context.Payload, "target", out var target))
        {
            if (!usernameValidator.IsValid(target, out var normalizedTarget))
            {
                await context.Connection.SendErrorAsync(
                    "Invalid target username",
                    context.CancellationToken,
                    context.RequestId);
                return;
            }

            targetUsername = normalizedTarget!;
        }
        else
        {
            await context.Connection.SendErrorAsync(
                "Missing targetUserId or target",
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

        Guid messageId;
        try
        {
            messageId = await chatService.SendPrivateMessageAsync(
                senderId,
                sender,
                targetUsername,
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
            new { target = targetUsername, messageId },
            context.CancellationToken);
    }
}
