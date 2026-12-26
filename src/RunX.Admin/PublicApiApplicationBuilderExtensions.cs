using Microsoft.AspNetCore.Builder;

namespace RunX.Admin;

/// <summary>Подключение публичных маршрутов в конвейер приложения после <c>Build()</c>.</summary>
public static class PublicApiApplicationBuilderExtensions
{
    /// <summary>
    /// Добавляет обработку межсайтовых запросов для публичных маршрутов: страница сайта открыта
    /// на другом источнике, и без заголовков CORS браузер не отдаст ей ответы. Политика берётся
    /// из маршрута (<c>RequireCors</c>), поэтому прочие маршруты заголовков не получают.
    /// Вызывается до <see cref="PublicApiEndpointRouteBuilderExtensions.MapPublicApi"/> и раньше
    /// ограничения скорости, чтобы предварительные запросы не расходовали лимит.
    /// </summary>
    public static IApplicationBuilder UsePublicApi(this IApplicationBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        return app.UseCors();
    }
}
