using System.Net.Http.Json;
using System.Text.Json;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.IntegrationTests.Support;

namespace ParallelChatServer.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class AuditEventsTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Authenticated_user_can_read_recent_audit_events()
    {
        var http = fixture.Factory.CreateClient();
        var (_, token, _) = await AuthTestHelper.RegisterAndLoginAsync(http);
        var authHttp = AuthTestHelper.CreateAuthenticatedClient(fixture.Factory, token);

        await using var ws = new WebSocketTestClient(fixture.Factory, token);
        await ws.ConnectAsync();
        await DrainPresenceEventsAsync(ws);

        var response = await authHttp.GetFromJsonAsync<JsonElement>("/api/audit/events?limit=20");
        var events = response.GetProperty("events").EnumerateArray().ToList();
        Assert.NotEmpty(events);

        Assert.Contains(
            events,
            e => e.GetProperty("type").GetString() == AuditEventTypes.UserConnected);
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
