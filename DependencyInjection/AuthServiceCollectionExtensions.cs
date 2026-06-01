using System.Text;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using ParallelChatServer.Application.Auth;
using ParallelChatServer.Application.Files;
using ParallelChatServer.Application.Messaging;
using ParallelChatServer.Application.Persistence;
using ParallelChatServer.Infrastructure.Files;
using ParallelChatServer.Configuration;
using ParallelChatServer.Infrastructure.Cors;
using ParallelChatServer.Domain.Entities;
using ParallelChatServer.Infrastructure.Persistence;

namespace ParallelChatServer.DependencyInjection;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddAuthInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));
        services.Configure<AuthOptions>(configuration.GetSection(AuthOptions.SectionName));
        services.Configure<CorsOptions>(configuration.GetSection(CorsOptions.SectionName));
        services.Configure<FileStorageOptions>(configuration.GetSection(FileStorageOptions.SectionName));

        services.AddDbContext<ChatDbContext>(options =>
            options.UseNpgsql(configuration.GetConnectionString("Default")));

        services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
        services.AddSingleton<IUsernameValidator, UsernameValidator>();
        services.AddSingleton<IJwtTokenService, JwtTokenService>();
        services.AddScoped<IRefreshTokenService, RefreshTokenService>();
        services.AddScoped<IAuthService, AuthService>();
        services.AddScoped<IUserLookup, UserLookup>();
        services.AddScoped<IMessageRepository, MessageRepository>();
        services.AddScoped<IGroupRepository, GroupRepository>();
        services.AddScoped<IEventLogService, EventLogService>();
        services.AddScoped<IMessageDeliveryService, MessageDeliveryService>();
        services.AddScoped<IMessageModificationService, MessageModificationService>();
        services.AddScoped<IAttachmentRepository, AttachmentRepository>();
        services.AddScoped<IFileStorageService, LocalFileStorageService>();
        services.AddSingleton<IContentTypeParser, ContentTypeParser>();
        services.AddScoped<IWebSocketAuthService, WebSocketAuthService>();

        var jwtOptions = configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? new JwtOptions();
        if (string.IsNullOrWhiteSpace(jwtOptions.SigningKey) || jwtOptions.SigningKey.Length < 32)
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey must be set (at least 32 characters). Use User Secrets or environment variable Jwt__SigningKey.");
        }

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
                    ClockSkew = TimeSpan.FromSeconds(30)
                };

                options.Events = new JwtBearerEvents
                {
                    OnMessageReceived = context =>
                    {
                        var accessToken = context.Request.Query["access_token"];
                        var path = context.HttpContext.Request.Path;
                        if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/ws"))
                            context.Token = accessToken;

                        return Task.CompletedTask;
                    }
                };
            });

        services.AddAuthorization();

        var authOptions = configuration.GetSection(AuthOptions.SectionName).Get<AuthOptions>()
            ?? new AuthOptions();

        services.AddRateLimiter(options =>
        {
            options.AddPolicy("login", httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = authOptions.LoginRateLimitPermitLimit,
                        Window = TimeSpan.FromSeconds(authOptions.LoginRateLimitWindowSeconds),
                        QueueLimit = 0
                    }));
        });

        var corsOptions = configuration.GetSection(CorsOptions.SectionName).Get<CorsOptions>() ?? new CorsOptions();
        var corsOrigins = corsOptions.AllowedOrigins ?? [];
        services.AddCors(options =>
        {
            options.AddPolicy("ChatCors", policy =>
            {
                policy.AllowAnyHeader().AllowAnyMethod();

                if (corsOptions.AllowLocalNetwork)
                {
                    policy.SetIsOriginAllowed(origin =>
                        LocalNetworkOriginMatcher.IsAllowed(origin)
                        || corsOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase));
                }
                else if (corsOrigins.Length > 0)
                {
                    policy.WithOrigins(corsOrigins);
                }
            });
        });

        return services;
    }
}
