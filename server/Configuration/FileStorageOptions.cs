namespace ParallelChatServer.Configuration;

public sealed class FileStorageOptions
{
    public const string SectionName = "FileStorage";

    public string StoragePath { get; set; } = "storage";
    public long MaxFileSizeBytes { get; set; } = 50 * 1024 * 1024;
    public string[] AllowedMimeTypes { get; set; } =
    [
        "image/jpeg",
        "image/png",
        "image/gif",
        "image/webp",
        "audio/mpeg",
        "audio/wav",
        "video/mp4",
        "video/webm",
        "video/quicktime",
        "application/pdf"
    ];
}
