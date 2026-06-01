namespace ParallelChatServer.Messaging;

public sealed class ClientSession
{
    public Guid? UserId { get; set; }
    public string? Username { get; set; }
    public bool IsAuthenticated => UserId is not null && Username is not null;
}
