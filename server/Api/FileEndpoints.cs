using System.Security.Claims;
using ParallelChatServer.Api.Contracts;
using ParallelChatServer.Application.Files;

namespace ParallelChatServer.Api;

public static class FileEndpoints
{
    public static void MapFileEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/files").RequireAuthorization();

        group.MapPost("/", UploadAsync).DisableAntiforgery();
        group.MapGet("/{fileId:guid}", DownloadAsync);
    }

    private static async Task<IResult> UploadAsync(
        IFormFile? file,
        ClaimsPrincipal user,
        IFileStorageService fileStorage,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (userId is null)
            return Results.Unauthorized();

        if (file is null || file.Length == 0)
            return Results.BadRequest(new { message = "Missing file" });

        try
        {
            await using var stream = file.OpenReadStream();
            var stored = await fileStorage.SaveAsync(
                userId.Value,
                stream,
                file.FileName,
                file.ContentType,
                file.Length,
                cancellationToken);

            var response = new FileUploadResponse(
                stored.Id,
                $"/api/files/{stored.Id}",
                stored.FileName,
                stored.MimeType,
                stored.Size);

            return Results.Created($"/api/files/{stored.Id}", response);
        }
        catch (ArgumentException ex)
        {
            return Results.BadRequest(new { message = ex.Message });
        }
    }

    private static async Task<IResult> DownloadAsync(
        Guid fileId,
        ClaimsPrincipal user,
        IFileStorageService fileStorage,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (userId is null)
            return Results.Unauthorized();

        if (!await fileStorage.CanUserAccessFileAsync(fileId, userId.Value, cancellationToken))
            return Results.NotFound();

        var result = await fileStorage.OpenReadAsync(fileId, cancellationToken);
        if (result is null)
            return Results.NotFound();

        var (stream, metadata) = result.Value;
        return Results.File(stream, metadata.MimeType, metadata.FileName, enableRangeProcessing: true);
    }
}
