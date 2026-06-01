using System.Security.Claims;
using ParallelChatServer.Api.Contracts;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Services;

namespace ParallelChatServer.Api;

public static class GroupEndpoints
{
    public static void MapGroupEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/groups").RequireAuthorization();

        group.MapPost("/", CreateGroupAsync);
        group.MapDelete("/{groupId:guid}", DeleteGroupAsync);
        group.MapPost("/{groupId:guid}/members", AddMemberAsync);
        group.MapGet("/{groupId:guid}/members", GetMembersAsync);
    }

    private static async Task<IResult> CreateGroupAsync(
        CreateGroupRequest body,
        ClaimsPrincipal user,
        IChatService chatService,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var username = user.GetUsername();
        if (userId is null || username is null)
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(body.Name))
            return Results.BadRequest(new { message = "Group name is required." });

        try
        {
            var created = await chatService.CreateGroupAsync(
                userId.Value,
                username,
                body.Name,
                cancellationToken);
            return Results.Created(
                $"/api/groups/{created.Id}",
                new CreateGroupResponse(created.Id, created.Name));
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("already exists"))
        {
            return Results.Conflict(new { message = ex.Message });
        }
    }

    private static async Task<IResult> AddMemberAsync(
        Guid groupId,
        AddGroupMemberRequest body,
        ClaimsPrincipal user,
        IChatService chatService,
        IGroupRepository groupRepository,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var username = user.GetUsername();
        if (userId is null || username is null)
            return Results.Unauthorized();

        if (string.IsNullOrWhiteSpace(body.Username))
            return Results.BadRequest(new { message = "Username is required." });

        var group = await groupRepository.GetByIdAsync(groupId, cancellationToken);
        if (group is null)
            return Results.NotFound();

        if (!await groupRepository.IsMemberAsync(group.Id, userId.Value, cancellationToken))
            return Results.Forbid();

        try
        {
            await chatService.AddGroupMemberAsync(
                userId.Value,
                username,
                group.Name,
                body.Username,
                cancellationToken);
            return Results.NoContent();
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { message = ex.Message });
        }
    }

    private static async Task<IResult> DeleteGroupAsync(
        Guid groupId,
        ClaimsPrincipal user,
        IChatService chatService,
        IGroupRepository groupRepository,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        var username = user.GetUsername();
        if (userId is null || username is null)
            return Results.Unauthorized();

        var group = await groupRepository.GetByIdAsync(groupId, cancellationToken);
        if (group is null)
            return Results.NotFound();

        try
        {
            await chatService.DeleteGroupAsync(userId.Value, username, group.Name, cancellationToken);
            return Results.NoContent();
        }
        catch (InvalidOperationException ex)
        {
            return Results.BadRequest(new { message = ex.Message });
        }
        catch (UnauthorizedAccessException)
        {
            return Results.Forbid();
        }
    }

    private static async Task<IResult> GetMembersAsync(
        Guid groupId,
        ClaimsPrincipal user,
        IChatService chatService,
        IGroupRepository groupRepository,
        CancellationToken cancellationToken)
    {
        var userId = user.GetUserId();
        if (userId is null)
            return Results.Unauthorized();

        var group = await groupRepository.GetByIdAsync(groupId, cancellationToken);
        if (group is null)
            return Results.NotFound();

        if (!await groupRepository.IsMemberAsync(group.Id, userId.Value, cancellationToken))
            return Results.Forbid();

        var members = await chatService.GetGroupMembersAsync(group.Name, cancellationToken);
        return Results.Json(new GroupMembersResponse(members));
    }
}
