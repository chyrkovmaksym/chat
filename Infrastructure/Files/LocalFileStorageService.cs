using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Files;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Infrastructure.Persistence;

namespace ParallelChatServer.Infrastructure.Files;

public sealed class LocalFileStorageService(
    ChatDbContext db,
    IOptions<FileStorageOptions> options,
    ILogger<LocalFileStorageService> logger) : IFileStorageService
{
    private readonly FileStorageOptions _options = options.Value;

    public async Task<StoredFile> SaveAsync(
        Guid ownerUserId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken = default)
    {
        ValidateUpload(fileName, contentType, contentLength);

        var fileId = Guid.NewGuid();
        var storageKey = $"{ownerUserId:N}/{fileId:N}.bin";
        var fullPath = GetFullPath(storageKey);

        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

        await using (var fileStream = new FileStream(
                         fullPath,
                         FileMode.CreateNew,
                         FileAccess.Write,
                         FileShare.None,
                         bufferSize: 81920,
                         useAsync: true))
        {
            await content.CopyToAsync(fileStream, cancellationToken);
        }

        var entity = new StoredFile
        {
            Id = fileId,
            OwnerUserId = ownerUserId,
            FileName = Path.GetFileName(fileName),
            MimeType = contentType,
            Size = contentLength,
            StorageKey = storageKey,
            CreatedAt = DateTime.UtcNow
        };

        db.StoredFiles.Add(entity);
        await db.SaveChangesAsync(cancellationToken);

        logger.LogInformation("Stored file {FileId} for user {UserId}", fileId, ownerUserId);
        return entity;
    }

    public Task<StoredFile?> GetMetadataAsync(Guid fileId, CancellationToken cancellationToken = default) =>
        db.StoredFiles.AsNoTracking().FirstOrDefaultAsync(f => f.Id == fileId, cancellationToken);

    public async Task<(Stream Stream, StoredFile Metadata)?> OpenReadAsync(
        Guid fileId,
        CancellationToken cancellationToken = default)
    {
        var metadata = await GetMetadataAsync(fileId, cancellationToken);
        if (metadata is null)
            return null;

        var fullPath = GetFullPath(metadata.StorageKey);
        if (!File.Exists(fullPath))
            return null;

        var stream = new FileStream(
            fullPath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 81920,
            useAsync: true);

        return (stream, metadata);
    }

    public Task<bool> IsOwnedByUserAsync(
        Guid fileId,
        Guid userId,
        CancellationToken cancellationToken = default) =>
        db.StoredFiles.AnyAsync(f => f.Id == fileId && f.OwnerUserId == userId, cancellationToken);

    public async Task<IReadOnlyList<StoredFile>> GetByIdsForUserAsync(
        IEnumerable<Guid> fileIds,
        Guid userId,
        CancellationToken cancellationToken = default)
    {
        var ids = fileIds.Distinct().ToList();
        if (ids.Count == 0)
            return Array.Empty<StoredFile>();

        return await db.StoredFiles
            .AsNoTracking()
            .Where(f => ids.Contains(f.Id) && f.OwnerUserId == userId)
            .ToListAsync(cancellationToken);
    }

    private void ValidateUpload(string fileName, string contentType, long size)
    {
        if (string.IsNullOrWhiteSpace(fileName))
            throw new ArgumentException("File name is required.", nameof(fileName));

        if (size <= 0)
            throw new ArgumentException("File is empty.", nameof(size));

        if (size > _options.MaxFileSizeBytes)
            throw new ArgumentException($"File exceeds maximum size of {_options.MaxFileSizeBytes} bytes.");

        if (!_options.AllowedMimeTypes.Contains(contentType, StringComparer.OrdinalIgnoreCase))
            throw new ArgumentException($"MIME type not allowed: {contentType}");
    }

    private string GetFullPath(string storageKey) =>
        Path.Combine(_options.StoragePath, storageKey.Replace('/', Path.DirectorySeparatorChar));
}
