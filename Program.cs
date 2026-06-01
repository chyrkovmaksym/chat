using ParallelChatServer.DependencyInjection;
using ParallelChatServer.WebSockets;

var builder = WebApplication.CreateBuilder(args);
builder.Services.AddChatServer(builder.Configuration);

var app = builder.Build();
app.UseWebSockets();
app.MapChatWebSocket();

app.Run(app.Configuration["Server:Url"] ?? "http://0.0.0.0:5050");
