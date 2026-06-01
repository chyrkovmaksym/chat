using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Application.Messaging;

public interface IContentTypeParser
{
    bool TryParse(string? contentType, out MessageContentType parsed, out string? error);

    string ToProtocolValue(MessageContentType contentType);
}
