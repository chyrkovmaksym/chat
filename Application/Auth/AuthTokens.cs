namespace ParallelChatServer.Application.Auth;

public sealed record AuthTokens(string AccessToken, string RefreshToken, int ExpiresIn);

public sealed record AuthResult(bool Success, AuthTokens? Tokens, string? Error, int StatusCode)
{
    public static AuthResult Ok(AuthTokens tokens) => new(true, tokens, null, 200);
    public static AuthResult Created(AuthTokens tokens) => new(true, tokens, null, 201);
    public static AuthResult Fail(string error, int statusCode) => new(false, null, error, statusCode);
}
