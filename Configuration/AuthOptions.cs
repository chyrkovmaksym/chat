namespace ParallelChatServer.Configuration;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public int MinPasswordLength { get; set; } = 8;
    public int LoginRateLimitPermitLimit { get; set; } = 10;
    public int LoginRateLimitWindowSeconds { get; set; } = 60;
}
