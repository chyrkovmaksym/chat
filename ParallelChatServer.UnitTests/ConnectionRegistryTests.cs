using ParallelChatServer.Infrastructure;
using ParallelChatServer.Services;

namespace ParallelChatServer.UnitTests;

public sealed class ConnectionRegistryTests
{
    [Fact]
    public void TryRemove_restores_entry_when_connection_instance_differs()
    {
        var registry = new ConnectionRegistry();
        var first = new ClientConnection(new Support.FakeWebSocket());
        var second = new ClientConnection(new Support.FakeWebSocket());

        registry.ReplaceConnection("alice", first);
        registry.ReplaceConnection("alice", second);

        var removedStale = registry.TryRemove("alice", first);
        var stillRegistered = registry.TryGetConnection("alice", out var current);

        Assert.False(removedStale);
        Assert.True(stillRegistered);
        Assert.Same(second, current);
    }

    [Fact]
    public void TryRemove_succeeds_for_active_connection()
    {
        var registry = new ConnectionRegistry();
        var connection = new ClientConnection(new Support.FakeWebSocket());

        registry.ReplaceConnection("bob", connection);

        var removed = registry.TryRemove("bob", connection);

        Assert.True(removed);
        Assert.False(registry.TryGetConnection("bob", out _));
    }
}
