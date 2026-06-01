using ParallelChatServer.Messaging;
using ParallelChatServer.Messaging.Handlers;
using ParallelChatServer.Services;
using ParallelChatServer.WebSockets;

namespace ParallelChatServer.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddChatServer(this IServiceCollection services)
    {
        services.AddSingleton<IChatService, ChatService>();
        services.AddSingleton<WebSocketSessionLoop>();
        services.AddSingleton<MessageDispatcher>();

        services.AddSingleton<IMessageHandler, RegisterMessageHandler>();
        services.AddSingleton<IMessageHandler, PrivateMessageHandler>();
        services.AddSingleton<IMessageHandler, JoinGroupMessageHandler>();
        services.AddSingleton<IMessageHandler, GroupMessageHandler>();

        return services;
    }
}
