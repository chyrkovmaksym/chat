using System.Text.Json;
using System.Text.Json.Serialization;

namespace ParallelChatServer.Protocol;

public static class ServerMessageFactory
{
    public const int ProtocolVersion = 2;

    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(string type, string? requestId, object payload) =>
        JsonSerializer.Serialize(
            new ServerEnvelope(type, requestId, payload),
            SerializerOptions);

    public static string CreateAck(string? requestId, object payload) =>
        Serialize(ServerMessageTypes.Ack, requestId, payload);

    public static string CreateEvent(string? requestId, string name, object data) =>
        Serialize(ServerMessageTypes.Event, requestId, new EventPayload(name, data));

    public static string CreateMessage(object payload) =>
        Serialize(ServerMessageTypes.Message, null, payload);

    public static string CreateError(string? requestId, string message) =>
        Serialize(ServerMessageTypes.Error, requestId, new ErrorPayload(message));

    private sealed record ServerEnvelope(
        [property: JsonPropertyName("v")] int Version,
        [property: JsonPropertyName("type")] string Type,
        [property: JsonPropertyName("requestId")] string? RequestId,
        [property: JsonPropertyName("payload")] object Payload)
    {
        public ServerEnvelope(string type, string? requestId, object payload)
            : this(ProtocolVersion, type, requestId, payload)
        {
        }
    }

    private sealed record EventPayload(string Name, object Data);

    private sealed record ErrorPayload(string Message);
}
