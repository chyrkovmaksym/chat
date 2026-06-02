using System.IdentityModel.Tokens.Jwt;
using Microsoft.Extensions.Options;
using ParallelChatServer.Application.Auth;
using ParallelChatServer.Configuration;
using ParallelChatServer.Domain.Entities;

namespace ParallelChatServer.UnitTests;

public sealed class JwtTokenServiceTests
{
    private static JwtTokenService CreateService(string signingKey = "test-signing-key-at-least-32-characters-long") =>
        new(Options.Create(new JwtOptions
        {
            Issuer = "ParallelChatServer",
            Audience = "ParallelChatClient",
            SigningKey = signingKey,
            AccessTokenMinutes = 15,
        }));

    [Fact]
    public void CreateAccessToken_and_validate_roundtrip()
    {
        var service = CreateService();
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "alice",
            PasswordHash = "hash",
        };

        var tokens = service.CreateAccessToken(user);

        Assert.False(string.IsNullOrWhiteSpace(tokens.AccessToken));
        Assert.True(service.TryValidateAccessToken(tokens.AccessToken, out var principal));
        Assert.NotNull(principal);
        var username = principal!.FindFirst(JwtRegisteredClaimNames.UniqueName)?.Value
            ?? principal.FindFirst("unique_name")?.Value
            ?? principal.Identity?.Name;
        Assert.Equal("alice", username);
    }

    [Fact]
    public void TryValidateAccessToken_rejects_tampered_token()
    {
        var service = CreateService();
        var other = CreateService("another-signing-key-32-chars-minimum!!");
        var user = new User
        {
            Id = Guid.NewGuid(),
            Username = "bob",
            PasswordHash = "hash",
        };

        var token = service.CreateAccessToken(user).AccessToken;

        Assert.False(other.TryValidateAccessToken(token, out _));
    }
}
