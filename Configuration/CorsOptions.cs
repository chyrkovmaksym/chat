namespace ParallelChatServer.Configuration;

public sealed class CorsOptions
{
    public const string SectionName = "Cors";

    public string[] AllowedOrigins { get; set; } = [];

    /// <summary>
    /// When true, allow any origin whose host is localhost or a private LAN address (10/8, 172.16/12, 192.168/16).
    /// Use only in Development; production should use explicit <see cref="AllowedOrigins"/>.
    /// </summary>
    public bool AllowLocalNetwork { get; set; }
}
