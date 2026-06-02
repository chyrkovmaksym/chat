using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace ParallelChatServer.IntegrationTests.Support;

internal static class AuthTestHelper
{
    public static async Task<(string Username, string AccessToken, Guid UserId)> RegisterAndLoginAsync(
        HttpClient http,
        string? username = null)
    {
        username ??= $"user_{Guid.NewGuid():N}"[..12];
        var password = "Password1!";

        var register = await http.PostAsJsonAsync(
            "/api/auth/register",
            new { username, password });

        register.EnsureSuccessStatusCode();

        var login = await http.PostAsJsonAsync(
            "/api/auth/login",
            new { username, password });

        login.EnsureSuccessStatusCode();
        var body = await login.Content.ReadFromJsonAsync<JsonElement>();
        var accessToken = body.GetProperty("accessToken").GetString()
            ?? throw new InvalidOperationException("Missing accessToken");

        http.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);

        var userId = await ResolveUserIdAsync(http, username);

        return (username, accessToken, userId);
    }

    public static HttpClient CreateAuthenticatedClient(
        ChatWebApplicationFactory factory,
        string accessToken)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", accessToken);
        return client;
    }

    private static async Task<Guid> ResolveUserIdAsync(HttpClient http, string username)
    {
        var response = await http.GetAsync(
            $"/api/users/resolve?usernames={Uri.EscapeDataString(username)}");
        response.EnsureSuccessStatusCode();
        var doc = await response.Content.ReadFromJsonAsync<JsonElement>();
        var users = doc.GetProperty("users");
        return Guid.Parse(users[0].GetProperty("id").GetString()!);
    }
}
