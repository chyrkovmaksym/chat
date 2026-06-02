using System.Text.Json;
using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Messaging;

public sealed class MessageContext
{
    public required ClientConnection Connection { get; init; }
    public required ClientSession Session { get; init; }
    public string? RequestId { get; init; }
    public required JsonElement Payload { get; init; }
    public required CancellationToken CancellationToken { get; init; }
}
