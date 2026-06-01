using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.Application.Persistence;

public interface IUserLookup
{
    Task<User?> GetByUsernameAsync(string username, CancellationToken cancellationToken = default);

    Task<User?> GetByIdAsync(Guid userId, CancellationToken cancellationToken = default);
}
