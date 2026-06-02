using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Auth;
using ParallelChatServer.Configuration;

namespace ParallelChatServer.UnitTests;

public sealed class UsernameValidatorTests
{
    private static UsernameValidator CreateValidator(int maxLength = 32) =>
        new(Options.Create(new ChatOptions { MaxUsernameLength = maxLength }));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Rejects_empty_or_whitespace(string? username)
    {
        var validator = CreateValidator();
        Assert.False(validator.IsValid(username, out _));
    }

    [Fact]
    public void Rejects_username_over_max_length()
    {
        var validator = CreateValidator(maxLength: 5);
        Assert.False(validator.IsValid("toolongname", out _));
    }

    [Fact]
    public void Rejects_internal_whitespace()
    {
        var validator = CreateValidator();
        Assert.False(validator.IsValid("alice bob", out _));
    }

    [Fact]
    public void Accepts_and_trims_valid_username()
    {
        var validator = CreateValidator();
        Assert.True(validator.IsValid("  alice  ", out var normalized));
        Assert.Equal("alice", normalized);
    }
}
