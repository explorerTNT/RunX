using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;

namespace RunX.Admin;

/// <summary>
/// Маршруты панели: Razor Pages из сборки библиотеки и JSON-маршрут состояния. Все они
/// живут под <c>/admin</c> и ограничены политикой скорости. Вызывается после
/// <see cref="AdminApplicationBuilderExtensions.UseAdmin"/>.
/// </summary>
public static class AdminEndpointRouteBuilderExtensions
{
    /// <summary>Добавляет маршруты панели. Повторный вызов <c>MapRazorPages</c> в хосте не нужен.</summary>
    public static IEndpointRouteBuilder MapAdmin(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);

        routes.MapRazorPages().RequireRateLimiting(AdminRateLimit.PolicyName);
        routes
            .MapGet(AdminAuthentication.ApiPathPrefix + "status", AdminStatusEndpoint.HandleAsync)
            .RequireAuthorization(AdminAuthorization.PolicyName)
            .RequireRateLimiting(AdminRateLimit.PolicyName);
        return routes;
    }
}
