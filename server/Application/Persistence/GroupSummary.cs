namespace ParallelChatServer.Application.Persistence;

public sealed record GroupSummary(Guid Id, string Name, bool IsOwner);
