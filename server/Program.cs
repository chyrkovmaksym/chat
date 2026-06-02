using Microsoft.EntityFrameworkCore;
using ParallelChatServer.Api;
using ParallelChatServer.DependencyInjection;
using ParallelChatServer.Infrastructure.Persistence;
using ParallelChatServer.WebSockets;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddAuthInfrastructure(builder.Configuration);
builder.Services.AddChatServer(builder.Configuration);

var app = builder.Build();

if (!app.Environment.IsEnvironment("Testing"))
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<ChatDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger("Startup");
    var pending = await db.Database.GetPendingMigrationsAsync();
    if (pending.Any())
    {
        logger.LogInformation("Applying database migrations: {Migrations}", string.Join(", ", pending));
        await db.Database.MigrateAsync();
    }
}

app.UseCors("ChatCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseWebSockets();
app.MapAuthEndpoints();
app.MapFileEndpoints();
app.MapConversationEndpoints();
app.MapGroupEndpoints();
app.MapUserEndpoints();
app.MapAuditEndpoints();
app.MapChatWebSocket();
app.MapGet("/health", () => Results.Ok(new { status = "healthy" }));

app.Run(app.Configuration["Server:Url"] ?? "http://0.0.0.0:5050");

public partial class Program;
