using System.Collections.Concurrent;
using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public sealed class ConnectionRegistry : IConnectionRegistry
{
    private readonly ConcurrentDictionary<string, ClientConnection> _activeUsers = new();

    public ClientConnection? ReplaceConnection(string username, ClientConnection connection)
    {
        ClientConnection? replaced = null;
        _activeUsers.AddOrUpdate(
            username,
            connection,
            (_, old) =>
            {
                replaced = old;
                return connection;
            });
        return replaced;
    }

    public bool TryRemove(string username, ClientConnection connection)
    {
        if (!_activeUsers.TryRemove(username, out var removed))
            return false;

        if (ReferenceEquals(removed, connection))
            return true;

        _activeUsers.TryAdd(username, removed);
        return false;
    }

    public bool TryGetConnection(string username, out ClientConnection connection) =>
        _activeUsers.TryGetValue(username, out connection!);

    public IReadOnlyList<string> GetOnlineUsernames() =>
        _activeUsers.Keys.OrderBy(static u => u, StringComparer.Ordinal).ToArray();

    public IEnumerable<ClientConnection> GetAllConnections() => _activeUsers.Values;
}
