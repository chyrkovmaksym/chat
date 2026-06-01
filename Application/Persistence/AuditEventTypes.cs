namespace ParallelChatServer.Application.Persistence;

public static class AuditEventTypes
{
    public const string UserConnected = "user.connected";
    public const string UserDisconnected = "user.disconnected";
    public const string MessageSent = "message.sent";
    public const string MessageDelivered = "message.delivered";
    public const string MessageDropped = "message.dropped";
    public const string GroupJoined = "group.joined";
    public const string GroupLeft = "group.left";
}
