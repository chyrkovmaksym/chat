namespace ParallelChatServer.Protocol;

public static class ServerEvents
{
    public const string UserOnline = "user.online";
    public const string UserOffline = "user.offline";
    public const string UsersList = "users.list";
    public const string GroupsList = "groups.list";
    public const string GroupJoined = "group.joined";
    public const string GroupLeft = "group.left";
}
