using ParallelChatServer.Services;

namespace ParallelChatServer.UnitTests;

public sealed class PrivateDeliveryLockTests
{
    [Fact]
    public async Task SameUserId_serializes_acquire()
    {
        var gate = new PrivateDeliveryLock();
        var userId = Guid.NewGuid();
        var firstHolding = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var releaseFirst = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondEntered = 0;

        var first = Task.Run(async () =>
        {
            await using (await gate.AcquireAsync(userId))
            {
                firstHolding.SetResult();
                await releaseFirst.Task.WaitAsync(TimeSpan.FromSeconds(3));
            }
        });

        await firstHolding.Task.WaitAsync(TimeSpan.FromSeconds(3));

        var second = Task.Run(async () =>
        {
            await using (await gate.AcquireAsync(userId))
                Interlocked.Exchange(ref secondEntered, 1);
        });

        await Task.Delay(100);
        Assert.Equal(0, Volatile.Read(ref secondEntered));

        releaseFirst.SetResult();
        await second.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.Equal(1, Volatile.Read(ref secondEntered));
        await first.WaitAsync(TimeSpan.FromSeconds(3));
    }

    [Fact]
    public async Task DifferentUserIds_acquire_in_parallel()
    {
        var gate = new PrivateDeliveryLock();
        var entered = 0;

        var tasks = Enumerable.Range(0, 4).Select(_ => Task.Run(async () =>
        {
            await using (await gate.AcquireAsync(Guid.NewGuid()))
            {
                Interlocked.Increment(ref entered);
                await Task.Delay(50);
            }
        }));

        await Task.WhenAll(tasks).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(4, Volatile.Read(ref entered));
    }
}
