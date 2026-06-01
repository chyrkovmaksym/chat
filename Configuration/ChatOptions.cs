namespace ParallelChatServer.Configuration;

public sealed class ChatOptions
{
    public const string SectionName = "Chat";

    public int MaxMessageBytes { get; set; } = 65536;
    public int MaxOfflineMessagesPerUser { get; set; } = 100;
    public int MaxUsernameLength { get; set; } = 32;
}
