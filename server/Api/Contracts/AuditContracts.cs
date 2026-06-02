namespace ParallelChatServer.Api.Contracts;

public sealed record AuditEventDto(
    Guid Id,
    string Type,
    Guid? UserId,
    string? Username,
    object? Payload,
    DateTime CreatedAt);

public sealed record AuditEventsResponse(IReadOnlyList<AuditEventDto> Events);
