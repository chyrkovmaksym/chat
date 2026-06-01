namespace ParallelChatServer.Services;

public interface IPresenceGraceService
{
    void CancelPendingOffline(string username);

    void ScheduleOffline(string username, Func<CancellationToken, Task> onOffline);
}
