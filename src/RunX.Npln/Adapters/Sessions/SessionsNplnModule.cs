using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RunX.Npln.Domain.Sessions;
using RunX.Npln.Ports.Sessions;

namespace RunX.Npln.Adapters.Sessions;

/// <summary>
/// Группа сессий: комнаты, публичный подбор, служба сессий (почтовый ящик сигналов),
/// UDP-отвеччик STUN и уборка. Настройки лежат в разделе Npln:Sessions.
/// </summary>
public static class SessionsNplnModule
{
    public static IServiceCollection AddSessionsNpln(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<NplnSessionsOptions>().Bind(configuration.GetSection(NplnSessionsOptions.SectionName));
        return AddCore(services);
    }

    /// <summary>Та же регистрация с настройками из кода: для тестов и для хоста, который собирает настройки сам.</summary>
    public static IServiceCollection AddSessionsNpln(this IServiceCollection services, Action<NplnSessionsOptions> configure)
    {
        services.AddOptions<NplnSessionsOptions>().Configure(configure);
        return AddCore(services);
    }

    /// <summary>Три службы группы на одном слушателе.</summary>
    public static void MapSessionsNpln(this IEndpointRouteBuilder app, int port)
    {
        _ = port;
        app.MapGrpcService<GameSessionsService>();
        app.MapGrpcService<MatchmakerService>();
        app.MapGrpcService<GamesyncService>();
    }

    /// <summary>
    /// Только служба сессий: игра подключается к ней отдельным соединением, поэтому хост может
    /// объявить её ещё и на отдельном слушателе (Npln:SessionPort).
    /// </summary>
    public static void MapSessionsGamesync(this IEndpointRouteBuilder app) => app.MapGrpcService<GamesyncService>();

    private static IServiceCollection AddCore(IServiceCollection services)
    {
        services.TryAddSingleton<INplnSessionSigner, NplnSessionKey>();
        services.AddSingleton<NplnSessionTokenIssuer>();
        services.TryAddSingleton<INplnMatchResultSink, InMemoryMatchResultSink>();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<NplnSessionsOptions>>().Value);
        services.AddSingleton(provider => NplnSessionEndpoints.Resolve(
            provider.GetRequiredService<NplnSessionsOptions>(),
            provider.GetRequiredService<NplnOptions>()));
        services.AddSingleton(provider =>
        {
            var options = provider.GetRequiredService<NplnSessionsOptions>();
            var endpoints = provider.GetRequiredService<NplnSessionEndpoints>();
            return new NplnSessionPolicy(
                provider.GetRequiredService<NplnOptions>().TokenLifetime,
                options.DelegationLifetime,
                options.AliasLifetime,
                options.RoomLifetime,
                options.MatchmakingWaitLimit,
                TimeSpan.FromHours(1),
                options.DefaultRoomCapacity,
                endpoints.SessionHost,
                endpoints.SessionPort);
        });
        services.AddSingleton<INplnSessionStore, InMemoryNplnSessionStore>();
        services.AddSingleton<NplnWatchHub>();
        services.AddSingleton<NplnSessionEventDispatcher>();
        services.AddSingleton<NplnSessionRunner>();
        services.AddSingleton<NplnRoomCommands>();
        services.AddSingleton<NplnRoomEntryCommands>();
        services.AddSingleton<NplnDelegationCommands>();
        services.AddSingleton<NplnConnectivityCommands>();
        services.AddSingleton<NplnMatchmakingCommands>();
        services.AddSingleton<NplnGamesyncTokenCommands>();
        services.AddSingleton<NplnDocumentCommands>();
        services.AddSingleton<NplnKeepUserSessionFactory>();
        services.AddSingleton<StunResponder>();
        services.AddHostedService(provider => provider.GetRequiredService<StunResponder>());
        services.AddHostedService<NplnSessionSweeper>();
        return services;
    }
}
