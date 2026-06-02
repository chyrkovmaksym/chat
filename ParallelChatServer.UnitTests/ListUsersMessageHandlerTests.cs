using System.Text.Json;
using Moq;
using ParallelChatServer.Messaging;
using ParallelChatServer.Messaging.Handlers;
using ParallelChatServer.Protocol;
using ParallelChatServer.Services;
using ParallelChatServer.UnitTests.Support;

namespace ParallelChatServer.UnitTests;

public sealed class ListUsersMessageHandlerTests
{
    [Fact]
    public async Task HandleAsync_sends_users_list_event()
    {
        var chat = new Mock<IChatService>();
        chat.Setup(s => s.GetOnlineUsernames()).Returns(["alice", "bob"]);

        var handler = new ListUsersMessageHandler(chat.Object);
        var connection = new CapturingClientConnection();
        var session = new ClientSession { UserId = Guid.NewGuid(), Username = "alice" };

        using var payload = JsonDocument.Parse("{}");
        var context = new MessageContext
        {
            Connection = connection,
            Session = session,
            RequestId = "list-1",
            Payload = payload.RootElement.Clone(),
            CancellationToken = CancellationToken.None,
        };

        await handler.HandleAsync(context);

        Assert.Single(connection.Outbound);
        var doc = ServerEnvelopeParser.ParseLast(connection.Outbound[0]);
        Assert.Equal("event", ServerEnvelopeParser.GetType(doc));
        Assert.Equal(ServerEvents.UsersList, ServerEnvelopeParser.GetEventName(doc));
    }
}
