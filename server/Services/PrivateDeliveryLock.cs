using System.Collections.Concurrent;

namespace ParallelChatServer.Services;

public sealed class PrivateDeliveryLock : IPrivateDeliveryLock
{
    private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _locks = new();

    public async ValueTask<IAsyncDisposable> AcquireAsync(
        Guid targetUserId,
        CancellationToken cancellationToken = default)
    {
        var sem = _locks.GetOrAdd(targetUserId, static _ => new SemaphoreSlim(1, 1));
        await sem.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new Releaser(sem);
    }

    private sealed class Releaser(SemaphoreSlim sem) : IAsyncDisposable
    {
        public ValueTask DisposeAsync()
        {
            sem.Release();
            return ValueTask.CompletedTask;
        }
    }
}
