namespace ParallelChatServer.Services;

public interface IPrivateDeliveryLock
{
    ValueTask<IAsyncDisposable> AcquireAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default);
}
