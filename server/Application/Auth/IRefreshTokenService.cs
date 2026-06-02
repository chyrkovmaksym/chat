using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Application.Auth;

public interface IRefreshTokenService
{
    Task<string> CreateAsync(User user, CancellationToken cancellationToken = default);

    Task<User?> ValidateAndConsumeAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task RevokeAsync(string refreshToken, CancellationToken cancellationToken = default);
}
