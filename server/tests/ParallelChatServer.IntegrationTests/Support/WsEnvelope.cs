using System.Text.Json;

namespace ParallelChatServer.IntegrationTests.Support;

internal sealed record WsEnvelope(
    int Version,
    string Type,
    string? RequestId,
    JsonElement Payload)
{
    public static WsEnvelope Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        return new WsEnvelope(
            root.GetProperty("v").GetInt32(),
            root.GetProperty("type").GetString() ?? string.Empty,
            root.TryGetProperty("requestId", out var rid) && rid.ValueKind != JsonValueKind.Null
                ? rid.GetString()
                : null,
            root.GetProperty("payload").Clone());
    }

    public string? EventName =>
        Type == "event" && Payload.TryGetProperty("name", out var name)
            ? name.GetString()
            : null;

    public JsonElement EventData =>
        Payload.GetProperty("data");

    public string? ErrorMessage =>
        Type == "error" && Payload.TryGetProperty("message", out var msg)
            ? msg.GetString()
            : null;
}
