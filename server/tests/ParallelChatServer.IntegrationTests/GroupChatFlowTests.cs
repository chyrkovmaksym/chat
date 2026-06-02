using System.Net.Http.Json;
using System.Text.Json;
using ParallelChatServer.IntegrationTests.Support;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class GroupChatFlowTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Group_message_reaches_member()
    {
        var httpOwner = fixture.Factory.CreateClient();
        var httpMember = fixture.Factory.CreateClient();
        var (_, ownerToken, _) = await AuthTestHelper.RegisterAndLoginAsync(httpOwner);
        var (memberName, memberToken, _) = await AuthTestHelper.RegisterAndLoginAsync(httpMember);

        await using var ownerWs = new WebSocketTestClient(fixture.Factory, ownerToken);
        await using var memberWs = new WebSocketTestClient(fixture.Factory, memberToken);
        await ownerWs.ConnectAsync();
        await memberWs.ConnectAsync();
        await DrainPresenceEventsAsync(ownerWs);
        await DrainPresenceEventsAsync(memberWs);

        var groupName = $"grp_{Guid.NewGuid():N}"[..10];
        var created = await ownerWs.SendActionAndWaitForAsync(
            ChatActions.CreateGroup,
            new { group = groupName },
            e => e.Type == "ack" && e.RequestId == "cg-1",
            "cg-1");
        var groupId = created.Payload.GetProperty("groupId").GetGuid();

        var memberAddedTask = Task.Run(() =>
            memberWs.WaitForAsync(
                e => e.Type == "event" && e.EventName == ServerEvents.GroupMemberAdded,
                CancellationToken.None));

        await ownerWs.SendActionAndWaitForAsync(
            ChatActions.AddGroupMember,
            new { group = groupName, username = memberName },
            e => e.Type == "ack" && e.RequestId == "add-1",
            "add-1");

        await memberAddedTask;

        var memberMessageTask = Task.Run(() =>
            memberWs.WaitForMessageAsync(
                e => e.Payload.GetProperty("group").GetString() == groupName,
                CancellationToken.None));

        await ownerWs.SendActionAndWaitForAsync(
            ChatActions.GroupMessage,
            new { groupId, message = "hello group" },
            e => e.Type == "ack" && e.RequestId == "gm-1",
            "gm-1");

        var msg = await memberMessageTask;
        Assert.Equal("hello group", msg.Payload.GetProperty("text").GetString());
    }

    [Fact]
    public async Task Member_leaving_does_not_clear_group_history_for_others()
    {
        var httpOwner = fixture.Factory.CreateClient();
        var httpLeaver = fixture.Factory.CreateClient();
        var httpStay = fixture.Factory.CreateClient();
        var (_, ownerToken, _) = await AuthTestHelper.RegisterAndLoginAsync(httpOwner);
        var (leaverName, leaverToken, _) = await AuthTestHelper.RegisterAndLoginAsync(httpLeaver);
        var (stayName, stayToken, _) = await AuthTestHelper.RegisterAndLoginAsync(httpStay);

        await using var ownerWs = new WebSocketTestClient(fixture.Factory, ownerToken);
        await using var leaverWs = new WebSocketTestClient(fixture.Factory, leaverToken);
        await using var stayWs = new WebSocketTestClient(fixture.Factory, stayToken);
        await ownerWs.ConnectAsync();
        await leaverWs.ConnectAsync();
        await stayWs.ConnectAsync();
        await DrainPresenceEventsAsync(ownerWs);
        await DrainPresenceEventsAsync(leaverWs);
        await DrainPresenceEventsAsync(stayWs);

        var groupName = $"grp_{Guid.NewGuid():N}"[..10];
        var created = await ownerWs.SendActionAndWaitForAsync(
            ChatActions.CreateGroup,
            new { group = groupName },
            e => e.Type == "ack" && e.RequestId == "cg-2",
            "cg-2");
        var groupId = created.Payload.GetProperty("groupId").GetGuid();

        var leaverJoinedTask = Task.Run(() =>
            leaverWs.WaitForAsync(
                e => e.Type == "event" && e.EventName == ServerEvents.GroupMemberAdded,
                CancellationToken.None));

        await ownerWs.SendActionAndWaitForAsync(
            ChatActions.AddGroupMember,
            new { group = groupName, username = leaverName },
            e => e.Type == "ack" && e.RequestId == "add-leaver",
            "add-leaver");

        await leaverJoinedTask;

        var stayJoinedTask = Task.Run(() =>
            stayWs.WaitForAsync(
                e => e.Type == "event" && e.EventName == ServerEvents.GroupMemberAdded,
                CancellationToken.None));

        await ownerWs.SendActionAndWaitForAsync(
            ChatActions.AddGroupMember,
            new { group = groupName, username = stayName },
            e => e.Type == "ack" && e.RequestId == "add-stay",
            "add-stay");

        await stayJoinedTask;

        var leaverMessageTask = Task.Run(() => leaverWs.WaitForAsync(e => e.Type == "message"));
        var stayMessageTask = Task.Run(() => stayWs.WaitForAsync(e => e.Type == "message"));

        await ownerWs.SendActionAndWaitForAsync(
            ChatActions.GroupMessage,
            new { groupId, message = "before leave" },
            e => e.Type == "ack" && e.RequestId == "gm-before",
            "gm-before");

        await leaverMessageTask;
        await stayMessageTask;

        var stayLeftTask = Task.Run(() =>
            stayWs.WaitForAsync(
                e => e.Type == "event" && e.EventName == ServerEvents.GroupLeft,
                CancellationToken.None));

        await leaverWs.SendActionAndWaitForAsync(
            ChatActions.LeaveGroup,
            new { groupId, group = groupName },
            e => e.Type == "ack" && e.RequestId == "leave-1",
            "leave-1");

        await stayLeftTask;

        await leaverWs.SendActionAndWaitForAsync(
            ChatActions.LeaveGroup,
            new { groupId, group = groupName },
            e => e.Type == "ack" && e.RequestId == "leave-2",
            "leave-2");

        var stayHttp = AuthTestHelper.CreateAuthenticatedClient(fixture.Factory, stayToken);
        var history = await stayHttp.GetFromJsonAsync<JsonElement>(
            $"/api/conversations/groups/{groupId}/messages");

        var messages = history.GetProperty("messages").EnumerateArray().ToList();
        Assert.NotEmpty(messages);
        Assert.Contains(
            messages,
            m => m.GetProperty("text").GetString() == "before leave");

        var leftMessages = messages
            .Count(m => m.GetProperty("text").GetString() == $"{leaverName} left the group");
        Assert.Equal(1, leftMessages);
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
