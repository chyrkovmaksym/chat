using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Application.Files;

public interface IFileStorageService
{
    Task<StoredFile> SaveAsync(
        Guid ownerUserId,
        Stream content,
        string fileName,
        string contentType,
        long contentLength,
        CancellationToken cancellationToken = default);

    Task<StoredFile?> GetMetadataAsync(Guid fileId, CancellationToken cancellationToken = default);

    Task<(Stream Stream, StoredFile Metadata)?> OpenReadAsync(
        Guid fileId,
        CancellationToken cancellationToken = default);

    Task<bool> IsOwnedByUserAsync(
        Guid fileId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<bool> CanUserAccessFileAsync(
        Guid fileId,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<StoredFile>> GetByIdsForUserAsync(
        IEnumerable<Guid> fileIds,
        Guid userId,
        CancellationToken cancellationToken = default);

    Task DeleteUnreferencedAsync(
        IEnumerable<Guid> candidateFileIds,
        CancellationToken cancellationToken = default);
}
