using System.Text.Json;

namespace ParallelChatServer.Protocol;

public static class JsonPayloadReader
{
    public static bool TryGetAction(JsonElement payload, out string action)
    {
        action = string.Empty;

        if (!TryGetRequiredString(payload, "action", out var value))
            return false;

        action = value;
        return true;
    }

    public static bool TryGetRequiredString(JsonElement payload, string name, out string value)
    {
        value = string.Empty;

        if (!payload.TryGetProperty(name, out var element))
            return false;

        if (element.ValueKind != JsonValueKind.String)
            return false;

        var text = element.GetString();
        if (text is null)
            return false;

        value = text;
        return true;
    }

    public static bool TryGetRequiredStrings(
        JsonElement payload,
        string firstName,
        string secondName,
        out string first,
        out string second)
    {
        first = string.Empty;
        second = string.Empty;

        if (!TryGetRequiredString(payload, firstName, out first))
            return false;

        if (!TryGetRequiredString(payload, secondName, out second))
            return false;

        return true;
    }

    public static bool TryGetOptionalString(JsonElement payload, string name, out string? value)
    {
        value = null;

        if (!payload.TryGetProperty(name, out var element))
            return true;

        if (element.ValueKind == JsonValueKind.Null)
            return true;

        if (element.ValueKind != JsonValueKind.String)
            return false;

        value = element.GetString();
        return true;
    }

    public static bool TryGetOptionalGuid(JsonElement payload, string name, out Guid? value)
    {
        value = null;

        if (!payload.TryGetProperty(name, out var element))
            return true;

        if (element.ValueKind == JsonValueKind.Null)
            return true;

        if (element.ValueKind != JsonValueKind.String)
            return false;

        var text = element.GetString();
        if (string.IsNullOrWhiteSpace(text))
            return true;

        if (!Guid.TryParse(text, out var id))
            return false;

        value = id;
        return true;
    }

    public static bool TryGetGuidArray(JsonElement payload, string name, out IReadOnlyList<Guid> values)
    {
        values = Array.Empty<Guid>();

        if (!payload.TryGetProperty(name, out var element) || element.ValueKind != JsonValueKind.Array)
            return true;

        var list = new List<Guid>();
        foreach (var item in element.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.String)
                return false;

            var text = item.GetString();
            if (!Guid.TryParse(text, out var id))
                return false;

            list.Add(id);
        }

        values = list;
        return true;
    }
}
