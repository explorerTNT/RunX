using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RunX.Npln.Domain;
using RunX.Npln.Domain.Content;
using RunX.Npln.Ports.Content;

namespace RunX.Npln.Adapters.Content;

/// <summary>
/// Службы записей игрока: ugcstore (документы и вложения), CloudSave, GameRecord, CoopScenario,
/// UserScreening, Replay, Locker и Canola. Все держатся на двух хранилищах в памяти процесса:
/// общем хранилище документов и хранилище пользовательского контента.
/// </summary>
public static class ContentNplnModule
{
    /// <summary>
    /// Своих настроек у группы нет: CloudSave пользуется NplnOptions каркаса (UnlockPrivateBattle,
    /// StarterLevel), пределы записей зашиты в NplnContentLimits.
    /// </summary>
    public static IServiceCollection AddContentNpln(this IServiceCollection services, IConfiguration configuration)
    {
        _ = configuration;
        services.TryAddSingleton<INplnDocumentStore, InMemoryDocumentStore>();
        services.TryAddSingleton<INplnUgcStore, InMemoryUgcStore>();
        services.TryAddSingleton<NplnShortCodes>();
        services.TryAddSingleton<UgcDocumentReader>();
        services.TryAddSingleton<UgcDocumentCommitter>();
        services.TryAddSingleton<UgcShortAliases>();
        services.TryAddSingleton<UgcAttachmentLinks>();
        services.TryAddSingleton<PlazaCatalog>();
        services.TryAddSingleton<GameRecordTags>();
        services.TryAddSingleton<UgcstoreService>();
        services.TryAddSingleton<UgcScreeningService>();
        services.TryAddSingleton<CloudSaveService>();
        services.TryAddSingleton<GameRecordService>();
        services.TryAddSingleton<CoopScenarioService>();
        services.TryAddSingleton<UserScreeningService>();
        services.TryAddSingleton<ReplayService>();
        services.TryAddSingleton<LockerService>();
        services.TryAddSingleton<CanolaService>();
        return services;
    }

    /// <summary>Порт отдельным аргументом зарезервирован: вложенные файлы пойдут отдельным HTTP-адресом.</summary>
    public static void MapContentNpln(this IEndpointRouteBuilder app, int port)
    {
        _ = port;
        app.MapGrpcService<UgcstoreService>();
        app.MapGrpcService<UgcScreeningService>();
        app.MapGrpcService<CloudSaveService>();
        app.MapGrpcService<GameRecordService>();
        app.MapGrpcService<CoopScenarioService>();
        app.MapGrpcService<UserScreeningService>();
        app.MapGrpcService<ReplayService>();
        app.MapGrpcService<LockerService>();
        app.MapGrpcService<CanolaService>();
    }
}
