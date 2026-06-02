using System.Text.Json;
using Microsoft.Extensions.Logging.Abstractions;
using ParallelChatServer.Messaging;
using ParallelChatServer.Messaging.Handlers;
using ParallelChatServer.Protocol;
using ParallelChatServer.UnitTests.Support;

namespace ParallelChatServer.UnitTests;

public sealed class MessageDispatcherTests
{
    [Fact]
    public async Task Unknown_action_returns_error_envelope()
    {
        var dispatcher = CreateDispatcher();
        var connection = new CapturingClientConnection();
        var context = CreateContext(connection, actionPayload: "{}", authenticated: true);

        await dispatcher.DispatchAsync("not_a_real_action", context);

        Assert.Single(connection.Outbound);
        var doc = ServerEnvelopeParser.ParseLast(connection.Outbound[0]);
        Assert.Equal("error", ServerEnvelopeParser.GetType(doc));
        Assert.Contains("Unknown action", ServerEnvelopeParser.GetErrorMessage(doc));
    }

    [Fact]
    public async Task Unauthenticated_private_message_returns_not_authenticated()
    {
        var dispatcher = CreateDispatcher();
        var connection = new CapturingClientConnection();
        var context = CreateContext(connection, actionPayload: """{"message":"hi","target":"bob"}""");

        await dispatcher.DispatchAsync(ChatActions.PrivateMessage, context);

        Assert.Single(connection.Outbound);
        var doc = ServerEnvelopeParser.ParseLast(connection.Outbound[0]);
        Assert.Equal("error", ServerEnvelopeParser.GetType(doc));
        Assert.Equal("Not authenticated", ServerEnvelopeParser.GetErrorMessage(doc));
    }

    [Fact]
    public async Task Ping_without_auth_returns_ack()
    {
        var dispatcher = CreateDispatcher();
        var connection = new CapturingClientConnection();
        var context = CreateContext(connection, actionPayload: "{}");

        await dispatcher.DispatchAsync(ChatActions.Ping, context);

        Assert.Single(connection.Outbound);
        var doc = ServerEnvelopeParser.ParseLast(connection.Outbound[0]);
        Assert.Equal("ack", ServerEnvelopeParser.GetType(doc));
    }

    private static MessageDispatcher CreateDispatcher()
    {
        IMessageHandler[] handlers =
        [
            new PingMessageHandler(),
        ];

        return new MessageDispatcher(handlers, NullLogger<MessageDispatcher>.Instance);
    }

    private static MessageContext CreateContext(
        CapturingClientConnection connection,
        string actionPayload,
        bool authenticated = false)
    {
        var session = new ClientSession();
        if (authenticated)
        {
            session.UserId = Guid.NewGuid();
            session.Username = "alice";
        }

        using var payloadDoc = JsonDocument.Parse(actionPayload);
        return new MessageContext
        {
            Connection = connection,
            Session = session,
            RequestId = "req-1",
            Payload = payloadDoc.RootElement.Clone(),
            CancellationToken = CancellationToken.None,
        };
    }
}
