namespace ParallelChatServer.Application.Persistence;

public sealed record AuditEventRecord(
    Guid Id,
    string Type,
    Guid? UserId,
    string? Username,
    string PayloadJson,
    DateTime CreatedAt);
