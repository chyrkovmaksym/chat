namespace ParallelChatServer.Application.Persistence;

public interface IEventLogService
{
    Task LogAsync(
        string type,
        Guid? userId,
        object payload,
        CancellationToken cancellationToken = default);
}
