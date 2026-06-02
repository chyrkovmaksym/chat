using System.Text.Json;
using ParallelChatServer.Api.Contracts;
using ParallelChatServer.Application.Persistence;

namespace ParallelChatServer.Api;

public static class AuditEndpoints
{
    private static readonly JsonSerializerOptions PayloadReadOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static void MapAuditEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/audit").RequireAuthorization();
        group.MapGet("/events", GetRecentEventsAsync);
    }

    private static async Task<IResult> GetRecentEventsAsync(
        int? limit,
        IEventLogService eventLog,
        CancellationToken cancellationToken)
    {
        var rows = await eventLog.GetRecentAsync(limit ?? 50, cancellationToken);
        var events = rows.Select(row =>
        {
            object? payload = null;
            try
            {
                payload = JsonSerializer.Deserialize<JsonElement>(row.PayloadJson);
            }
            catch (JsonException)
            {
                payload = row.PayloadJson;
            }

            return new AuditEventDto(
                row.Id,
                row.Type,
                row.UserId,
                row.Username,
                payload,
                row.CreatedAt);
        }).ToList();

        return Results.Json(new AuditEventsResponse(events));
    }
}
