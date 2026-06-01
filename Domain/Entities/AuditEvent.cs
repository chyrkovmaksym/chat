namespace ParallelChatServer.Domain.Entities;

public sealed class AuditEvent
{
    public Guid Id { get; set; }
    public required string Type { get; set; }
    public Guid? UserId { get; set; }
    public required string PayloadJson { get; set; }
    public DateTime CreatedAt { get; set; }

    public User? User { get; set; }
}
