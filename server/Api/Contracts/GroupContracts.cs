namespace ParallelChatServer.Api.Contracts;

public sealed record CreateGroupRequest(string Name);

public sealed record CreateGroupResponse(Guid Id, string Name);

public sealed record AddGroupMemberRequest(string Username);

public sealed record GroupMembersResponse(IReadOnlyList<string> Members);

public sealed record UserSearchItemDto(Guid Id, string Username);

public sealed record UserSearchResponse(IReadOnlyList<UserSearchItemDto> Users);

public sealed record UserProfileResponse(Guid Id, string Username);

public sealed record ResolveUsersResponse(IReadOnlyList<UserProfileResponse> Users);
