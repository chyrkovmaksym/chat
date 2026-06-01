using ParallelChatServer.Infrastructure;

namespace ParallelChatServer.Services;

public sealed class PresenceNotifier(
    IConnectionRegistry registry,
    ILogger<PresenceNotifier> logger) : IPresenceNotifier
{
    public async Task BroadcastEventAsync(
        string eventName,
        object data,
        ClientConnection? exclude = null,
        string? requestId = null,
        CancellationToken cancellationToken = default)
    {
        var tasks = new List<Task>();
        foreach (var connection in registry.GetAllConnections())
        {
            if (exclude is not null && ReferenceEquals(connection, exclude))
                continue;

            tasks.Add(SendSafeAsync(connection, eventName, data, requestId, cancellationToken));
        }

        await Task.WhenAll(tasks);
        logger.LogDebug("Broadcast event {EventName} to {Count} connections", eventName, tasks.Count);
    }

    public async Task SendEventToGroupMembersAsync(
        string groupName,
        IEnumerable<string> memberUsernames,
        string eventName,
        object data,
        string? excludeUsername = null,
        string? requestId = null,
        CancellationToken cancellationToken = default)
    {
        var tasks = new List<Task>();
        foreach (var member in memberUsernames)
        {
            if (excludeUsername is not null &&
                string.Equals(member, excludeUsername, StringComparison.Ordinal))
            {
                continue;
            }

            if (!registry.TryGetConnection(member, out var connection))
                continue;

            tasks.Add(SendSafeAsync(connection, eventName, data, requestId, cancellationToken));
        }

        await Task.WhenAll(tasks);
        logger.LogDebug(
            "Group {GroupName} event {EventName} sent to {Count} members",
            groupName,
            eventName,
            tasks.Count);
    }

    public async Task SendEventToUsersAsync(
        IEnumerable<string> usernames,
        string eventName,
        object data,
        string? requestId = null,
        CancellationToken cancellationToken = default)
    {
        var tasks = new List<Task>();
        foreach (var username in usernames.Distinct(StringComparer.Ordinal))
        {
            if (!registry.TryGetConnection(username, out var connection))
                continue;

            tasks.Add(SendSafeAsync(connection, eventName, data, requestId, cancellationToken));
        }

        await Task.WhenAll(tasks);
    }

    private static async Task SendSafeAsync(
        ClientConnection connection,
        string eventName,
        object data,
        string? requestId,
        CancellationToken cancellationToken)
    {
        try
        {
            await connection.SendEventAsync(requestId, eventName, data, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Connection may have closed during broadcast
        }
    }
}
