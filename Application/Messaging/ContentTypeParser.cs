using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Application.Messaging;

public sealed class ContentTypeParser : IContentTypeParser
{
    public bool TryParse(string? contentType, out MessageContentType parsed, out string? error)
    {
        parsed = MessageContentType.TextPlain;
        error = null;

        if (string.IsNullOrWhiteSpace(contentType))
            return true;

        var normalized = contentType.Trim().ToLowerInvariant();
        switch (normalized)
        {
            case "text/plain":
                parsed = MessageContentType.TextPlain;
                return true;
            case "text/markdown":
                parsed = MessageContentType.TextMarkdown;
                return true;
            default:
                error = $"Unsupported contentType: {contentType}";
                return false;
        }
    }

    public string ToProtocolValue(MessageContentType contentType) =>
        contentType switch
        {
            MessageContentType.TextMarkdown => "text/markdown",
            _ => "text/plain"
        };
}
