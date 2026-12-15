using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using RunX.SystemServices.ConnectionTest;

namespace RunX.SystemServices;

/// <summary>
/// Сборка служб, которые консоль проходит перед онлайн-режимом. Сейчас сюда входит проверка
/// соединения: ответы на запросы времени и внешнего адреса с сервера проверки.
/// </summary>
public static class SystemServicesModule
{
    /// <summary>
    /// Регистрирует службы модуля. Часы передаются снаружи, чтобы время можно было заменить в тестах.
    /// </summary>
    public static IServiceCollection AddSystemServices(this IServiceCollection services, TimeProvider? clock = null)
    {
        ArgumentNullException.ThrowIfNull(services);
        services.TryAddSingleton(clock ?? TimeProvider.System);
        return services;
    }

    /// <summary>Добавляет маршруты модуля. Вызывается после сборки конвейера хоста.</summary>
    public static IEndpointRouteBuilder MapSystemServices(this IEndpointRouteBuilder routes)
    {
        ArgumentNullException.ThrowIfNull(routes);
        routes.MapGet(ConnectionTestEndpoints.TimePath, ConnectionTestEndpoints.WriteTimeAsync);
        routes.MapGet(ConnectionTestEndpoints.IpPath, ConnectionTestEndpoints.WriteIpAsync);
        return routes;
    }
}
