using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Configuration;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;

namespace ParallelChatServer.Messaging.Handlers;

public sealed class GroupMessageHandler(
    IChatService chatService,
    IGroupRepository groupRepository,
    IContentTypeParser contentTypeParser,
    IOptions<ChatOptions> chatOptions) : AuthenticatedMessageHandler
{
    public override string Action => ChatActions.GroupMessage;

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

        string? groupName = null;
        if (JsonPayloadReader.TryGetOptionalGuid(context.Payload, "groupId", out var groupId) &&
            groupId is { } gid)
        {
            var group = await groupRepository.GetByIdAsync(gid, context.CancellationToken);
            if (group is null)
            {
                await context.Connection.SendErrorAsync(
                    "Group not found",
                    context.CancellationToken,
                    context.RequestId);
                return;
            }

            groupName = group.Name;
        }
        else if (JsonPayloadReader.TryGetRequiredString(context.Payload, "group", out var name))
        {
            groupName = name;
        }
        else
        {
            await context.Connection.SendErrorAsync(
                "Missing groupId or group",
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
            messageId = await chatService.SendGroupMessageAsync(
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
            new { group = groupName, messageId },
            context.CancellationToken);
    }
}
