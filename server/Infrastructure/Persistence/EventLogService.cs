using System.Text.Json;
using Microsoft.EntityFrameworkCore;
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

    public async Task<IReadOnlyList<AuditEventRecord>> GetRecentAsync(
        int limit,
        CancellationToken cancellationToken = default)
    {
        var take = Math.Clamp(limit, 1, 100);
        var rows = await db.AuditEvents
            .AsNoTracking()
            .OrderByDescending(e => e.CreatedAt)
            .Take(take)
            .Select(e => new AuditEventRecord(
                e.Id,
                e.Type,
                e.UserId,
                e.User != null ? e.User.Username : null,
                e.PayloadJson,
                e.CreatedAt))
            .ToListAsync(cancellationToken);

        return rows;
    }
}
