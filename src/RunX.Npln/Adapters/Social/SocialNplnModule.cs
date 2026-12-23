using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Регистрация социальных служб NPLN: друзья, присутствие, лобби, личные сообщения, расписание обслуживания.</summary>
public static class SocialNplnModule
{
    /// <summary>Добавляет социальные службы с настройками из раздела Npln:Social.</summary>
    public static IServiceCollection AddSocialNpln(this IServiceCollection services, IConfiguration configuration) =>
        AddSocialNpln(services, configuration.GetSection(SocialOptions.SectionName).Get<SocialOptions>() ?? new SocialOptions());

    /// <summary>Добавляет социальные службы с готовыми настройками.</summary>
    public static IServiceCollection AddSocialNpln(this IServiceCollection services, SocialOptions options)
    {
        services.AddSingleton(options);
        services.AddSingleton<SocialStreamLifetime>();
        services.AddSingleton<IPresenceRegistry, InMemoryPresenceRegistry>();
        services.AddSingleton<ILobbyFeed, InMemoryLobbyFeed>();
        services.AddSingleton<IDirectMessageStore, InMemoryDirectMessageStore>();
        services.AddSingleton<INplnSessionCompanions, NoSharedSessions>();
        services.AddSingleton<LobbyMessageCursor>();
        services.AddSingleton<FriendsService>();
        services.AddSingleton<PresenceService>();
        services.AddSingleton<LobbyMessagingService>();
        services.AddSingleton<MessagingService>();
        services.AddSingleton<MaintenanceScheduleService>();
        return services;
    }

    /// <summary>Подключает социальные службы к серверу gRPC. Порт не используется.</summary>
    public static void MapSocialNpln(this IEndpointRouteBuilder app, int port)
    {
        _ = port;
        app.MapGrpcService<FriendsService>();
        app.MapGrpcService<PresenceService>();
        app.MapGrpcService<LobbyMessagingService>();
        app.MapGrpcService<MessagingService>();
        app.MapGrpcService<MaintenanceScheduleService>();
    }
}
