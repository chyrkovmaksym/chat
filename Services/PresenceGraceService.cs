using System.Collections.Concurrent;
using Microsoft.Extensions.Options;
using ParallelChatServer.Configuration;

namespace ParallelChatServer.Services;

public sealed class PresenceGraceService(
    IOptions<ChatOptions> options,
    ILogger<PresenceGraceService> logger) : IPresenceGraceService
{
    private readonly ConcurrentDictionary<string, CancellationTokenSource> _pending =
        new(StringComparer.Ordinal);

    public void CancelPendingOffline(string username)
    {
        if (!_pending.TryRemove(username, out var cts))
            return;

        try
        {
            cts.Cancel();
        }
        catch (ObjectDisposedException)
        {
            // Already completed
        }

        cts.Dispose();
        logger.LogDebug("Cancelled pending offline for {Username}", username);
    }

    public void ScheduleOffline(string username, Func<CancellationToken, Task> onOffline)
    {
        CancelPendingOffline(username);

        var graceSeconds = Math.Max(0, options.Value.PresenceOfflineGraceSeconds);
        if (graceSeconds == 0)
        {
            _ = RunOfflineAsync(username, onOffline, null);
            return;
        }

        var cts = new CancellationTokenSource();
        if (!_pending.TryAdd(username, cts))
        {
            cts.Dispose();
            return;
        }

        logger.LogDebug(
            "Scheduled offline for {Username} in {Seconds}s",
            username,
            graceSeconds);

        _ = RunOfflineAsync(username, onOffline, cts);
    }

    private async Task RunOfflineAsync(
        string username,
        Func<CancellationToken, Task> onOffline,
        CancellationTokenSource? cts)
    {
        try
        {
            if (cts is not null)
            {
                var delay = TimeSpan.FromSeconds(options.Value.PresenceOfflineGraceSeconds);
                await Task.Delay(delay, cts.Token);
            }

            await onOffline(CancellationToken.None);
            logger.LogInformation("Broadcast offline for {Username} after grace", username);
        }
        catch (OperationCanceledException)
        {
            logger.LogDebug("Offline grace cancelled for {Username}", username);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Failed to run deferred offline for {Username}", username);
        }
        finally
        {
            if (cts is not null && _pending.TryRemove(username, out var removed))
            {
                if (ReferenceEquals(removed, cts))
                    cts.Dispose();
            }
        }
    }
}
