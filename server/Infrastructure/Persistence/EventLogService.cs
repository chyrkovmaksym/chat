using System.Text.Json;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Infrastructure.Persistence;

public sealed class EventLogService(ChatDbContext db) : IEventLogService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
    };

    public async Task LogAsync(
        string type,
        Guid? userId,
        object payload,
        CancellationToken cancellationToken = default)
    {
        var entry = new AuditEvent
        {
            Id = Guid.NewGuid(),
            Type = type,
            UserId = userId,
            PayloadJson = JsonSerializer.Serialize(payload, JsonOptions),
            CreatedAt = DateTime.UtcNow
        };

        db.AuditEvents.Add(entry);
        await db.SaveChangesAsync(cancellationToken);
    }
}
