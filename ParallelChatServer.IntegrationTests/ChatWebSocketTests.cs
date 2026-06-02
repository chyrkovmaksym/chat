using ParallelChatServer.IntegrationTests.Support;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class ChatWebSocketTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Register_login_and_list_users_over_websocket()
    {
        var http = fixture.Factory.CreateClient();
        var (_, token, _) = await AuthTestHelper.RegisterAndLoginAsync(http);

        await using var ws = new WebSocketTestClient(fixture.Factory, token);
        await ws.ConnectAsync();

        var frame = await ws.SendActionAndWaitForAsync(
            ChatActions.ListUsers,
            new { },
            e => e.Type == "event" && e.EventName == ServerEvents.UsersList,
            "list-1");

        var users = frame.EventData.GetProperty("users").EnumerateArray()
            .Select(e => e.GetString())
            .ToList();

        Assert.NotEmpty(users);
    }
}
