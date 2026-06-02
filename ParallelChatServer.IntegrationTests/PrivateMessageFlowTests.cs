using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ParallelChatServer.Domain.Enums;
using ParallelChatServer.Infrastructure.Persistence;
using ParallelChatServer.IntegrationTests.Support;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class PrivateMessageFlowTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Private_message_delivered_and_acknowledged()
    {
        var httpA = fixture.Factory.CreateClient();
        var httpB = fixture.Factory.CreateClient();
        var (userA, tokenA, _) = await AuthTestHelper.RegisterAndLoginAsync(httpA);
        var (_, tokenB, idB) = await AuthTestHelper.RegisterAndLoginAsync(httpB);

        await using var wsA = new WebSocketTestClient(fixture.Factory, tokenA);
        await using var wsB = new WebSocketTestClient(fixture.Factory, tokenB);
        await wsA.ConnectAsync();
        await wsB.ConnectAsync();

        await DrainPresenceEventsAsync(wsB);

        const string requestId = "pm-1";
        var incomingTask = Task.Run(() =>
            wsB.WaitForAsync(
                e => e.Type == "message" && e.Payload.GetProperty("from").GetString() == userA,
                CancellationToken.None));

        await wsA.SendActionAndWaitForAsync(
            ChatActions.PrivateMessage,
            new { targetUserId = idB, message = "hello from A" },
            e => e.Type == "ack" && e.RequestId == requestId,
            requestId);

        var incoming = await incomingTask;
        var messageId = Guid.Parse(incoming.Payload.GetProperty("messageId").GetString()!);

        await wsB.SendActionAndWaitForAsync(
            ChatActions.MessageAck,
            new { messageId = messageId.ToString() },
            e => e.Type == "ack",
            "ack-1");

        using (var scope = fixture.Factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
            var status = await db.ChatMessages
                .Where(m => m.Id == messageId)
                .Select(m => m.DeliveryStatus)
                .SingleAsync();

            Assert.Equal(DeliveryStatus.Delivered, status);
        }
    }

    [Fact]
    public async Task Offline_user_receives_pending_messages_after_reconnect()
    {
        var httpA = fixture.Factory.CreateClient();
        var httpB = fixture.Factory.CreateClient();
        var (_, tokenA, _) = await AuthTestHelper.RegisterAndLoginAsync(httpA);
        var (userB, tokenB, idB) = await AuthTestHelper.RegisterAndLoginAsync(httpB);

        await using (var wsB = new WebSocketTestClient(fixture.Factory, tokenB))
        {
            await wsB.ConnectAsync();
            await DrainPresenceEventsAsync(wsB);
        }

        await using var wsA = new WebSocketTestClient(fixture.Factory, tokenA);
        await wsA.ConnectAsync();
        await DrainPresenceEventsAsync(wsA);

        await wsA.SendActionAndWaitForAsync(
            ChatActions.PrivateMessage,
            new { targetUserId = idB, message = "queued while offline" },
            e => e.Type == "ack" && e.RequestId == "offline-1",
            "offline-1");

        await using var wsB2 = new WebSocketTestClient(fixture.Factory, tokenB);
        await wsB2.ConnectAsync();

        var frame = await wsB2.WaitForMessageAsync(
            e => e.Payload.TryGetProperty("text", out var text) &&
                 text.GetString() == "queued while offline");

        Assert.Equal(userB, frame.Payload.GetProperty("to").GetString());
    }

    [Fact]
    public async Task Reconnect_replaces_stale_socket_without_removing_active_session()
    {
        var http = fixture.Factory.CreateClient();
        var (username, token, _) = await AuthTestHelper.RegisterAndLoginAsync(http);

        await using (var ws1 = new WebSocketTestClient(fixture.Factory, token))
        {
            await ws1.ConnectAsync();
            await DrainPresenceEventsAsync(ws1);
        }

        await using var ws2 = new WebSocketTestClient(fixture.Factory, token);
        await ws2.ConnectAsync();

        var frame = await ws2.SendActionAndWaitForAsync(
            ChatActions.ListUsers,
            new { },
            e => e.Type == "event" && e.EventName == ServerEvents.UsersList,
            "after-replace");

        var users = frame.EventData.GetProperty("users").EnumerateArray()
            .Select(e => e.GetString())
            .ToList();

        Assert.Contains(username, users);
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
