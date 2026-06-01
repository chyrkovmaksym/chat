namespace ParallelChatServer.Domain.Entities;

public sealed class ChatGroup
{
    public Guid Id { get; set; }
    public required string Name { get; set; }
    public DateTime CreatedAt { get; set; }

    public ICollection<GroupMember> Members { get; set; } = [];
    public ICollection<ChatMessage> Messages { get; set; } = [];
}
