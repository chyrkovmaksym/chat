using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public interface IConnectionRegistry
{
    ClientConnection? ReplaceConnection(string username, ClientConnection connection);

    bool TryRemove(string username, ClientConnection connection);

    bool TryGetConnection(string username, out ClientConnection connection);

    IReadOnlyList<string> GetOnlineUsernames();

    IEnumerable<ClientConnection> GetAllConnections();
}
