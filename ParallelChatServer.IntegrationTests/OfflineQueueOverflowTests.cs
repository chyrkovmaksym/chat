using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ParallelChatServer.Domain.Enums;
using ParallelChatServer.Infrastructure.Persistence;
using ParallelChatServer.IntegrationTests.Support;
using ParallelChatServer.Protocol;

namespace ParallelChatServer.IntegrationTests;

[Collection(IntegrationCollection.Name)]
public sealed class OfflineQueueOverflowTests(IntegrationTestFixture fixture)
{
    [Fact]
    public async Task Pending_overflow_marks_oldest_messages_as_dropped()
    {
        var httpSender = fixture.Factory.CreateClient();
        var httpTarget = fixture.Factory.CreateClient();
        var (_, senderToken, _) = await AuthTestHelper.RegisterAndLoginAsync(httpSender);
        var (_, targetToken, targetId) = await AuthTestHelper.RegisterAndLoginAsync(httpTarget);

        await using var senderWs = new WebSocketTestClient(fixture.Factory, senderToken);
        await senderWs.ConnectAsync();

        const int overflowCount = 7;
        for (var i = 0; i < overflowCount; i++)
        {
            var requestId = $"overflow-{i}";
            await senderWs.SendActionAndWaitForAsync(
                ChatActions.PrivateMessage,
                new { targetUserId = targetId, message = $"msg-{i}" },
                e => e.Type == "ack" && e.RequestId == requestId,
                requestId);
        }

        using var scope = fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();

        var pending = await db.ChatMessages.CountAsync(
            m => m.TargetUserId == targetId && m.DeliveryStatus == DeliveryStatus.Pending);
        var dropped = await db.ChatMessages.CountAsync(
            m => m.TargetUserId == targetId && m.DeliveryStatus == DeliveryStatus.Dropped);

        Assert.Equal(5, pending);
        Assert.Equal(2, dropped);
    }
}
