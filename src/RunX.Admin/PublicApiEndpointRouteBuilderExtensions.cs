using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace RunX.Admin;

/// <summary>
/// Публичные маршруты для сайта проекта: статус «кто онлайн» и регистрация аккаунта RunX.
/// Оба публичные, без входа, отвечают только на имени сервера RunX (<c>RequireHost</c>),
/// только странице сайта (<c>RequireCors</c>) и с пределом частоты с одного адреса.
/// Без имени сервера (<see cref="PublicApiOptions.ServerHost"/> пусто) маршрутов нет.
/// </summary>
public static class PublicApiEndpointRouteBuilderExtensions
{
    /// <summary>Добавляет публичные маршруты. Вызывается после <see cref="PublicApiApplicationBuilderExtensions.UsePublicApi"/>.</summary>
    public static IEndpointRouteBuilder MapPublicApi(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        var options = routes.ServiceProvider.GetRequiredService<PublicApiOptions>();
        if (options.ServerHost.Length == 0)
        {
            return routes;
        }

        routes.MapGet(PublicStatusEndpoint.Path, PublicStatusEndpoint.HandleAsync)
            .RequireCors(PublicApiOptions.CorsPolicy)
            .RequireHost(options.ServerHost)
            .RequireRateLimiting(PublicApiRateLimit.StatusPolicyName);

        routes.MapMethods(PublicRegisterEndpoint.Path, [HttpMethods.Post, HttpMethods.Options], PublicRegisterEndpoint.HandleAsync)
            .RequireCors(PublicApiOptions.CorsPolicy)
            .RequireHost(options.ServerHost)
            .RequireRateLimiting(PublicApiRateLimit.RegisterPolicyName)
            .WithMetadata(new PublicRequestBodyLimit(PublicRegisterEndpoint.MaxBodyBytes));
        return routes;
    }
}
