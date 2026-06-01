using ParallelChatServer.Configuration;
using ParallelChatServer.Messaging;
using ParallelChatServer.Messaging.Handlers;
using ParallelChatServer.Services;
using ParallelChatServer.WebSockets;

namespace ParallelChatServer.DependencyInjection;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddChatServer(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<ChatOptions>(configuration.GetSection(ChatOptions.SectionName));

        services.AddSingleton<IConnectionRegistry, ConnectionRegistry>();
        services.AddSingleton<IPresenceNotifier, PresenceNotifier>();
        services.AddSingleton<IChatService, ChatService>();
        services.AddSingleton<WebSocketSessionLoop>();
        services.AddSingleton<MessageDispatcher>();

        services.AddSingleton<IMessageHandler, AuthenticateMessageHandler>();
        services.AddSingleton<IMessageHandler, PrivateMessageHandler>();
        services.AddSingleton<IMessageHandler, JoinGroupMessageHandler>();
        services.AddSingleton<IMessageHandler, LeaveGroupMessageHandler>();
        services.AddSingleton<IMessageHandler, GroupMessageHandler>();
        services.AddSingleton<IMessageHandler, ListUsersMessageHandler>();
        services.AddSingleton<IMessageHandler, ListGroupsMessageHandler>();
        services.AddSingleton<IMessageHandler, PingMessageHandler>();

        return services;
    }
}
