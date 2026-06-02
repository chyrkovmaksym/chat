using System.Security.Claims;
using ParallelChatServer.Api.Contracts;
using ParallelChatServer.Application.Persistence;

namespace ParallelChatServer.Api;

public static class UserEndpoints
{
    public static void MapUserEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/users").RequireAuthorization();

        group.MapGet("/search", SearchUsersAsync);
        group.MapGet("/resolve", ResolveUsersAsync);
        group.MapGet("/{userId:guid}", GetUserAsync);
    }

    private static async Task<IResult> SearchUsersAsync(
        string? q,
        int? limit,
        ClaimsPrincipal user,
        IUserLookup userLookup,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (userId is null)
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(q))
            return Results.Json(new UserSearchResponse(Array.Empty<UserSearchItemDto>()));

        var take = Math.Clamp(limit ?? 20, 1, 50);
        var users = await userLookup.SearchByUsernamePrefixAsync(
            q,
            userId.Value,
            take,
            cancellationToken);

        var items = users.Select(u => new UserSearchItemDto(u.Id, u.Username)).ToList();
        return Results.Json(new UserSearchResponse(items));
    }

    private static async Task<IResult> GetUserAsync(
        Guid userId,
        ClaimsPrincipal user,
        IUserLookup userLookup,
        CancellationToken cancellationToken)
    {
        if (user.GetUserId() is null)
            return Results.Unauthorized();

        var profile = await userLookup.GetByIdAsync(userId, cancellationToken);
        if (profile is null)
            return Results.NotFound();

        return Results.Json(new UserProfileResponse(profile.Id, profile.Username));
    }

    private static async Task<IResult> ResolveUsersAsync(
        string? usernames,
        ClaimsPrincipal user,
        IUserLookup userLookup,
        CancellationToken cancellationToken)
    {
        if (user.GetUserId() is null)
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(usernames))
            return Results.Json(new ResolveUsersResponse(Array.Empty<UserProfileResponse>()));

        var names = usernames
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

        var users = await userLookup.GetByUsernamesAsync(names, cancellationToken);
        var items = users.Select(u => new UserProfileResponse(u.Id, u.Username)).ToList();
        return Results.Json(new ResolveUsersResponse(items));
    }
}
