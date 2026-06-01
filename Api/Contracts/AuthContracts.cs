namespace ParallelChatServer.Api.Contracts;

public sealed record RegisterRequest(string Username, string Password);

public sealed record LoginRequest(string Username, string Password);

public sealed record RefreshRequest(string RefreshToken);

public sealed record LogoutRequest(string RefreshToken);

public sealed record AuthTokensResponse(string AccessToken, string RefreshToken, int ExpiresIn);
