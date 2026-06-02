using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;

namespace ParallelChatServer.IntegrationTests.Support;

public sealed class ChatWebApplicationFactory : WebApplicationFactory<Program>
{
    private readonly string _connectionString;

    public ChatWebApplicationFactory(string connectionString)
    {
        _connectionString = connectionString;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddJsonFile("appsettings.Testing.json", optional: false);
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = _connectionString,
                ["FileStorage:StoragePath"] = Path.Combine(
                    Path.GetTempPath(),
                    "parallelchat-tests",
                    Guid.NewGuid().ToString("N")),
            });
        });
    }
}
