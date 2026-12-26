using Microsoft.AspNetCore.Http;
using RunX.Admin.Ports;

namespace RunX.Admin;

/// <summary>
/// JSON-маршрут <c>GET /runx/public/status</c> для страницы сайта: живой статус «кто онлайн»,
/// только агрегаты. Публичный, без входа; отвечает только на имени сервера RunX и только
/// с частотой, которую разрешает политика скорости. Ответ разрешено кешировать на 10 секунд.
/// </summary>
public static class PublicStatusEndpoint
{
    /// <summary>Путь маршрута на сервере RunX.</summary>
    public const string Path = "/runx/public/status";

    /// <summary>Заголовок кеширования: агрегаты обновляются не чаще раза в 5 секунд.</summary>
    public const string CacheControl = "public, max-age=10";

    /// <summary>Обрабатывает запрос статуса.</summary>
    public static async Task<IResult> HandleAsync(HttpContext context, IPublicStatus status, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(status);

        context.Response.Headers.CacheControl = CacheControl;
        return Results.Json(await status.GetAsync(cancellationToken), PublicApiJson.Writing);
    }
}
