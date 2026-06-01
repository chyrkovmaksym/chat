using ParallelChatServer.Api.Contracts;
using ParallelChatServer.Application.Auth;

namespace ParallelChatServer.Api;

public static class AuthEndpoints
{
    public static void MapAuthEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/auth");

        group.MapPost("/register", RegisterAsync);
        group.MapPost("/login", LoginAsync).RequireRateLimiting("login");
        group.MapPost("/refresh", RefreshAsync);
        group.MapPost("/logout", LogoutAsync);
    }

    private static async Task<IResult> RegisterAsync(
        RegisterRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.RegisterAsync(
            request.Username,
            request.Password,
            cancellationToken);

        return ToResult(result);
    }

    private static async Task<IResult> LoginAsync(
        LoginRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.LoginAsync(
            request.Username,
            request.Password,
            cancellationToken);

        return ToResult(result);
    }

    private static async Task<IResult> RefreshAsync(
        RefreshRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        var result = await authService.RefreshAsync(request.RefreshToken, cancellationToken);
        return ToResult(result);
    }

    private static async Task<IResult> LogoutAsync(
        LogoutRequest request,
        IAuthService authService,
        CancellationToken cancellationToken)
    {
        await authService.LogoutAsync(request.RefreshToken, cancellationToken);
        return Results.NoContent();
    }

    private static IResult ToResult(AuthResult result)
    {
        if (!result.Success || result.Tokens is null)
            return Results.Json(new { message = result.Error }, statusCode: result.StatusCode);

        var body = new AuthTokensResponse(
            result.Tokens.AccessToken,
            result.Tokens.RefreshToken,
            result.Tokens.ExpiresIn);

        return result.StatusCode switch
        {
            StatusCodes.Status201Created => Results.Created("/api/auth/login", body),
            _ => Results.Json(body, statusCode: result.StatusCode)
        };
    }
}
