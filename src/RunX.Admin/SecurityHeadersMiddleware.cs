using Microsoft.AspNetCore.Http;

namespace RunX.Admin;

/// <summary>
/// Заголовки безопасности на каждый ответ панели: Content-Security-Policy без внешних
/// источников и без inline-скриптов, запрет встраивания в рамку, запрет угадывания типа
/// и запрета индексации. Страницы панели не кэшируются браузером.
/// </summary>
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    /// <summary>Политика содержания: разрешены только ресурсы с того же источника.</summary>
    public const string ContentSecurityPolicy =
        "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' data:; "
        + "font-src 'self'; connect-src 'self'; form-action 'self'; base-uri 'none'; "
        + "object-src 'none'; frame-ancestors 'none'";

    // Те же значения, которые ставит antiforgery: тогда он не заменяет заголовки и не пишет предупреждение.
    private const string DoNotCache = "no-cache, no-store";

    /// <summary>Добавляет заголовки и передаёт запрос дальше.</summary>
    public async Task InvokeAsync(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var headers = context.Response.Headers;
        headers.ContentSecurityPolicy = ContentSecurityPolicy;
        headers.XFrameOptions = "DENY";
        headers.XContentTypeOptions = "nosniff";
        headers["Referrer-Policy"] = "no-referrer";
        headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
        headers["X-Robots-Tag"] = "noindex, nofollow";

        if (IsAdminPage(context.Request.Path))
        {
            headers.CacheControl = DoNotCache;
            headers.Pragma = "no-cache";
        }

        await next(context);
    }

    // Страницы панели не кэшируются; статические файлы кэшируются и не содержат данных.
    private static bool IsAdminPage(PathString path) =>
        path.StartsWithSegments(AdminAuthentication.RootPath)
        && !path.StartsWithSegments(AdminAssets.RequestPath);
}
