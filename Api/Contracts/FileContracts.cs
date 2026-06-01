namespace ParallelChatServer.Api.Contracts;

public sealed record FileUploadResponse(
    Guid FileId,
    string Url,
    string FileName,
    string MimeType,
    long Size);
