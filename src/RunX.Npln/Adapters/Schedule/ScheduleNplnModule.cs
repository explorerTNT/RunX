using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln.Adapters;

/// <summary>Группа расписаний: расписание, фестиваль, счётчики сезонов и таблицы лидеров.</summary>
public static class ScheduleNplnModule
{
    /// <summary>
    /// Регистрирует службы группы, хранилища в памяти и фоновую службу, которая продлевает ротацию.
    /// Настройки берутся из раздела Npln:Schedule; их можно задать и через configure.
    /// </summary>
    public static IServiceCollection AddScheduleNpln(this IServiceCollection services, IConfiguration? configuration, Action<ScheduleOptions>? configure = null)
    {
        var options = services.AddOptions<ScheduleOptions>();
        if (configuration is not null)
        {
            options.Bind(configuration.GetSection(ScheduleOptions.SectionName));
        }

        if (configure is not null)
        {
            options.Configure(configure);
        }

        // Непригодные настройки замечаются при запуске хоста, а не во время игры.
        options.Validate(value => value.Problems().Count == 0, "Npln:Schedule: настройки непригодны").ValidateOnStart();
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<ScheduleOptions>>().Value);
        services.TryAddSingleton<IRotationStore, InMemoryRotationStore>();
        services.TryAddSingleton<ILeaderboardStore, InMemoryLeaderboardStore>();
        services.TryAddSingleton<IGlobalCounterStore, InMemoryGlobalCounterStore>();
        services.TryAddSingleton<IVerdictRecorder, InMemoryVerdictRecorder>();
        services.AddSingleton<RotationGenerator>();
        services.AddSingleton<RotationKeeper>();
        services.AddHostedService(provider => provider.GetRequiredService<RotationKeeper>());
        services.AddSingleton<ScheduleService>();
        services.AddSingleton<SplatfestService>();
        services.AddSingleton<CounterSeasonService>();
        services.AddSingleton<LeaderboardQueryService>();
        return services;
    }

    /// <summary>Службы группы на том же порту, что и остальные службы NPLN. Порт отдельным аргументом зарезервирован.</summary>
    public static void MapScheduleNpln(this IEndpointRouteBuilder app, int port)
    {
        _ = port;
        app.MapGrpcService<ScheduleService>();
        app.MapGrpcService<SplatfestService>();
        app.MapGrpcService<CounterSeasonService>();
        app.MapGrpcService<LeaderboardQueryService>();
    }
}
