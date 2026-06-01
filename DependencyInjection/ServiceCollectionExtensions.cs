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
        services.AddSingleton<IPrivateDeliveryLock, PrivateDeliveryLock>();
        services.AddSingleton<IPresenceNotifier, PresenceNotifier>();
        services.AddSingleton<IPresenceGraceService, PresenceGraceService>();
        services.AddScoped<IChatService, ChatService>();
        services.AddScoped<WebSocketSessionLoop>();
        services.AddScoped<MessageDispatcher>();

        services.AddScoped<IMessageHandler, AuthenticateMessageHandler>();
        services.AddScoped<IMessageHandler, PrivateMessageHandler>();
        services.AddScoped<IMessageHandler, JoinGroupMessageHandler>();
        services.AddScoped<IMessageHandler, CreateGroupMessageHandler>();
        services.AddScoped<IMessageHandler, AddGroupMemberMessageHandler>();
        services.AddScoped<IMessageHandler, LeaveGroupMessageHandler>();
        services.AddScoped<IMessageHandler, GroupMessageHandler>();
        services.AddScoped<IMessageHandler, ListUsersMessageHandler>();
        services.AddScoped<IMessageHandler, ListGroupsMessageHandler>();
        services.AddScoped<IMessageHandler, PingMessageHandler>();
        services.AddScoped<IMessageHandler, MessageAckHandler>();
        services.AddScoped<IMessageHandler, EditMessageHandler>();
        services.AddScoped<IMessageHandler, DeleteMessageHandler>();

        return services;
    }
}
