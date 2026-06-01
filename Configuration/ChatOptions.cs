namespace ParallelChatServer.Configuration;

public sealed class ChatOptions
{
    public const string SectionName = "Chat";

    public int MaxMessageBytes { get; set; } = 65536;
    public int MaxOfflineMessagesPerUser { get; set; } = 100;
    public int MaxUsernameLength { get; set; } = 32;
    public int HistoryLimit { get; set; } = 100;

    /// <summary>
    /// Delay before broadcasting user.offline after the last socket is removed from the registry.
    /// Cancelled if the same user reconnects within this window (reload, route change).
    /// </summary>
    public int PresenceOfflineGraceSeconds { get; set; } = 2;
}
