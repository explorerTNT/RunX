using Grpc.AspNetCore.Server;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using RunX.Npln.Adapters;
using RunX.Npln.Domain;
using RunX.Npln.Ports;

namespace RunX.Npln;

/// <summary>Сервер NPLN для Splatoon 3: службы тенанта и службы, общие для всех игр NPLN.</summary>
public static class NplnModule
{
    public static IServiceCollection AddNpln(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<NplnOptions>().Bind(configuration.GetSection(NplnOptions.SectionName));
        services.AddSingleton(provider => provider.GetRequiredService<IOptions<NplnOptions>>().Value);
        services.TryAddSingleton(TimeProvider.System);
        services.TryAddSingleton<INplnTokenSigner, EphemeralEs256TokenSigner>();
        services.AddSingleton<INplnRefreshTokenStore, InMemoryRefreshTokenStore>();
        services.AddSingleton<INplnUserRegistry, InMemoryUserRegistry>();
        services.AddSingleton<RunXPlayerDirectory>();
        services.AddSingleton<INplnPlayerDirectory>(provider =>
        {
            var inner = provider.GetRequiredService<RunXPlayerDirectory>();
            return provider.GetRequiredService<NplnOptions>().SelfFriendWhenAlone
                ? new SelfFriendDirectory(inner, provider.GetRequiredService<INplnUserRegistry>())
                : inner;
        });
        services.AddSingleton<NplnTokenIssuer>();
        services.AddSingleton<NplnIdentityResolver>();
        services.AddSingleton(NplnTenant.Splatoon3);
        services.AddSingleton<NplnRpcInterceptor>();
        services.AddGrpc(options => options.Interceptors.Add<NplnRpcInterceptor>());
        return services;
    }

    /// <summary>Журнал каждого gRPC-запроса до его обработки: ставится в конвейере раньше маршрутов.</summary>
    public static IApplicationBuilder UseNplnRequestLog(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseMiddleware<NplnRequestLog>();
    }

    /// <summary>
    /// Службы входа и справочника игроков. Остальные службы добавляются своими методами Map.
    /// Порт отдельным аргументом зарезервирован: служебные вызовы идут только по HTTP/2, обычный HTTP их не достигает.
    /// </summary>
    public static void MapNpln(this IEndpointRouteBuilder app, int port)
    {
        _ = port;
        app.MapGrpcService<AuthService>();
        app.MapGrpcService<UserDirectoryService>();
    }
}
