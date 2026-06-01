using Microsoft.Extensions.Options;
using ParallelChatServer.Configuration;

namespace ParallelChatServer.Application.Auth;

public interface IUsernameValidator
{
    bool IsValid(string? username, out string? normalized);
}

public sealed class UsernameValidator(IOptions<ChatOptions> options) : IUsernameValidator
{
    public bool IsValid(string? username, out string? normalized)
    {
        normalized = username?.Trim();

        if (string.IsNullOrEmpty(normalized))
            return false;

        if (normalized.Length > options.Value.MaxUsernameLength)
            return false;

        return normalized.All(c => !char.IsWhiteSpace(c));
    }
}
