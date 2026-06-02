namespace ParallelChatServer.Protocol;

public static class ChatActions
{
    public const string Authenticate = "authenticate";
    public const string PrivateMessage = "private_message";
    public const string JoinGroup = "join_group";
    public const string CreateGroup = "create_group";
    public const string AddGroupMember = "add_group_member";
    public const string GroupMessage = "group_message";
    public const string LeaveGroup = "leave_group";
    public const string ListUsers = "list_users";
    public const string ListGroups = "list_groups";
    public const string Ping = "ping";
    public const string MessageAck = "message_ack";
    public const string EditMessage = "edit_message";
    public const string DeleteMessage = "delete_message";
}
