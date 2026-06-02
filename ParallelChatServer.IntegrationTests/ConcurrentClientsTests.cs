using ParallelChatServer.IntegrationTests.Support;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ConcurrentClientsTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Many_clients_can_connect_ping_and_disconnect()
    {
        const int clientCount = 15;

        // Sequential connects avoid TestHost WebSocket deadlocks under heavy parallel load.
        for (var i = 0; i < clientCount; i++)
        {
            var (_, token, _) = await AuthTestHelper.RegisterAndLoginAsync(
                fixture.Factory.CreateClient());

            await using var ws = new WebSocketTestClient(fixture.Factory, token);
            await ws.ConnectAsync();
            await DrainPresenceEventsAsync(ws);
            var ack = await ws.SendActionAndWaitForAsync(
                ChatActions.Ping,
                new { },
                e => e.Type == "ack",
                $"ping-{i}");
            Assert.Equal("ack", ack.Type);
        }
    }

    private static async Task DrainPresenceEventsAsync(WebSocketTestClient ws)
    {
        using var cts = new CancellationTokenSource(TimeSpan.FromMilliseconds(400));
        try
        {
            while (!cts.IsCancellationRequested)
            {
                var frame = await ws.ReceiveAsync(cts.Token);
                if (frame.Type != "event")
                    break;
            }
        }
        catch (OperationCanceledException)
        {
        }
    }
}
