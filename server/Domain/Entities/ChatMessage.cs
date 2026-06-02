using ParallelChatServer.Domain.Enums;

namespace ParallelChatServer.Domain.Entities;

public sealed class ChatMessage
{
    public Guid Id { get; set; }
    public Guid SenderId { get; set; }
    public Guid? TargetUserId { get; set; }
    public Guid? GroupId { get; set; }
    public required string Content { get; set; }
    public MessageContentType ContentType { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? EditedAt { get; set; }
    public DeliveryStatus DeliveryStatus { get; set; }

    public User Sender { get; set; } = null!;
    public User? TargetUser { get; set; }
    public ChatGroup? Group { get; set; }
    public ICollection<MessageAttachment> Attachments { get; set; } = [];
}
