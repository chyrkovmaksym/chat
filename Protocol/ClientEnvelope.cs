using System.Text.Json;

namespace ParallelChatServer.Protocol;

public sealed class ClientEnvelope
{
    public required int Version { get; init; }
    public required string Action { get; init; }
    public string? RequestId { get; init; }
    public JsonElement Payload { get; init; }

    public static bool TryParse(string json, out ClientEnvelope? envelope, out string? error)
    {
        envelope = null;
        error = null;

        JsonElement root;
        try
        {
            root = JsonSerializer.Deserialize<JsonElement>(json);
        }
        catch (JsonException)
        {
            error = "Invalid JSON";
            return false;
        }

        if (!root.TryGetProperty("v", out var versionElement) ||
            versionElement.ValueKind != JsonValueKind.Number ||
            !versionElement.TryGetInt32(out var version))
        {
            error = "Missing or invalid v";
            return false;
        }

        if (version != ServerMessageFactory.ProtocolVersion)
        {
            error = $"Unsupported protocol version: {version}";
            return false;
        }

        if (!JsonPayloadReader.TryGetRequiredString(root, "action", out var action))
        {
            error = "Missing action";
            return false;
        }

        string? requestId = null;
        if (root.TryGetProperty("requestId", out var requestIdElement) &&
            requestIdElement.ValueKind == JsonValueKind.String)
        {
            requestId = requestIdElement.GetString();
        }

        if (!root.TryGetProperty("payload", out var payload) ||
            payload.ValueKind != JsonValueKind.Object)
        {
            error = "Missing payload object";
            return false;
        }

        envelope = new ClientEnvelope
        {
            Version = version,
            Action = action,
            RequestId = requestId,
            Payload = payload
        };
        return true;
    }
}
