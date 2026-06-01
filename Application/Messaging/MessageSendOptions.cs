using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Application.Messaging;

public sealed class MessageSendOptions
{
    public MessageContentType ContentType { get; init; } = MessageContentType.TextPlain;
    public IReadOnlyList<Guid> AttachmentIds { get; init; } = [];
}
