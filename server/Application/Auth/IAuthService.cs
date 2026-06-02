namespace ParallelChatServer.Application.Auth;

public interface IAuthService
{
    Task<AuthResult> RegisterAsync(string username, string password, CancellationToken cancellationToken = default);

    Task<AuthResult> LoginAsync(string username, string password, CancellationToken cancellationToken = default);

    Task<AuthResult> RefreshAsync(string refreshToken, CancellationToken cancellationToken = default);

    Task<bool> LogoutAsync(string refreshToken, CancellationToken cancellationToken = default);
}
