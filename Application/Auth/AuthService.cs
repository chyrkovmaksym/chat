using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Infrastructure.Persistence;

namespace ParallelChatServer.Application.Auth;

public sealed class AuthService(
    ChatDbContext db,
    IUsernameValidator usernameValidator,
    IJwtTokenService jwtTokenService,
    IRefreshTokenService refreshTokenService,
    IPasswordHasher<User> passwordHasher,
    IOptions<AuthOptions> authOptions,
    ILogger<AuthService> logger) : IAuthService
{
    public async Task<AuthResult> RegisterAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        var validationError = ValidateCredentials(username, password);
        if (validationError is not null)
            return AuthResult.Fail(validationError, StatusCodes.Status400BadRequest);

        if (!usernameValidator.IsValid(username, out var normalized))
            return AuthResult.Fail("Invalid username", StatusCodes.Status400BadRequest);

        if (await db.Users.AnyAsync(u => u.Username == normalized, cancellationToken))
            return AuthResult.Fail("Username already taken", StatusCodes.Status409Conflict);

        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = normalized!,
            PasswordHash = passwordHasher.HashPassword(null!, password),
            CreatedAt = DateTime.UtcNow
        };

        db.Users.Add(user);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex)
        {
            logger.LogWarning(ex, "Failed to register user {Username}", normalized);
            return AuthResult.Fail("Username already taken", StatusCodes.Status409Conflict);
        }

        var tokens = await IssueTokensAsync(user, cancellationToken);
        return AuthResult.Created(tokens);
    }

    public async Task<AuthResult> LoginAsync(
        string username,
        string password,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrEmpty(password))
            return AuthResult.Fail("Invalid credentials", StatusCodes.Status400BadRequest);

        var normalized = username.Trim();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == normalized, cancellationToken);
        if (user is null)
            return AuthResult.Fail("Invalid credentials", StatusCodes.Status401Unauthorized);

        var result = passwordHasher.VerifyHashedPassword(user, user.PasswordHash, password);
        if (result == PasswordVerificationResult.Failed)
            return AuthResult.Fail("Invalid credentials", StatusCodes.Status401Unauthorized);

        var tokens = await IssueTokensAsync(user, cancellationToken);
        return AuthResult.Ok(tokens);
    }

    public async Task<AuthResult> RefreshAsync(
        string refreshToken,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return AuthResult.Fail("Invalid refresh token", StatusCodes.Status400BadRequest);

        var user = await refreshTokenService.ValidateAndConsumeAsync(refreshToken, cancellationToken);
        if (user is null)
            return AuthResult.Fail("Invalid refresh token", StatusCodes.Status401Unauthorized);

        var tokens = await IssueTokensAsync(user, cancellationToken);
        return AuthResult.Ok(tokens);
    }

    public async Task<bool> LogoutAsync(string refreshToken, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(refreshToken))
            return false;

        await refreshTokenService.RevokeAsync(refreshToken, cancellationToken);
        return true;
    }

    private async Task<AuthTokens> IssueTokensAsync(User user, CancellationToken cancellationToken)
    {
        var access = jwtTokenService.CreateAccessToken(user);
        var refresh = await refreshTokenService.CreateAsync(user, cancellationToken);
        return access with { RefreshToken = refresh };
    }

    private string? ValidateCredentials(string username, string password)
    {
        if (string.IsNullOrWhiteSpace(username))
            return "Username is required";

        if (string.IsNullOrEmpty(password))
            return "Password is required";

        if (password.Length < authOptions.Value.MinPasswordLength)
            return $"Password must be at least {authOptions.Value.MinPasswordLength} characters";

        return null;
    }
}
