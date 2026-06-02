using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.UnitTests.Support;

internal sealed class CapturingClientConnection : ClientConnection
{
    public IList<string> Outbound { get; } = new List<string>();

    public CapturingClientConnection()
        : base(new FakeWebSocket())
    {
    }

    public override Task<bool> SendTextAsync(string message, CancellationToken cancellationToken = default)
    {
        Outbound.Add(message);
        return Task.FromResult(true);
    }
}
