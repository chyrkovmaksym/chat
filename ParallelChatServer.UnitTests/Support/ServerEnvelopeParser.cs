using System.Text.Json;

namespace ParallelChatServer.UnitTests.Support;

internal static class ServerEnvelopeParser
{
    public static JsonDocument ParseLast(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return JsonDocument.Parse(doc.RootElement.GetRawText());
    }

    public static string GetType(JsonDocument doc) =>
        doc.RootElement.GetProperty("type").GetString() ?? string.Empty;

    public static string? GetErrorMessage(JsonDocument doc) =>
        doc.RootElement.GetProperty("payload").GetProperty("message").GetString();

    public static string? GetEventName(JsonDocument doc)
    {
        if (GetType(doc) != "event")
            return null;

        return doc.RootElement.GetProperty("payload").GetProperty("name").GetString();
    }
}
