using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace RunX.Admin;

/// <summary>
/// Ограничение скорости для панели: с одного адреса принимается не более заданного числа
/// попыток входа в минуту (защита от перебора) и не более заданного числа запросов
/// к страницам. Адрес берётся из соединения, а не из заголовков, которые клиент подделывает.
/// </summary>
public static class AdminRateLimit
{
    /// <summary>Имя политики для <c>RequireRateLimiting</c>.</summary>
    public const string PolicyName = "runx-admin";

    /// <summary>
    /// Путь маршрута привязки для домашней программы RunX Link: его запросы считаются попытками входа
    /// и попадают в то же окно, что и вход в панель.
    /// </summary>
    public const string ConsoleLinkPath = "/runx/console-link";

    private const string LoginSuffix = "|login";
    private const string PagesSuffix = "|pages";

    /// <summary>Создаёт функцию разбиения по адресу для зарегистрированных настроек.</summary>
    public static Func<HttpContext, RateLimitPartition<string>> CreatePartitioner(AdminOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return context => CreatePartition(context, options);
    }

    /// <summary>
    /// Возвращает ведро для запроса: отдельное фиксированное окно на минуту для попыток
    /// входа и общее для остальных запросов.
    /// </summary>
    public static RateLimitPartition<string> CreatePartition(HttpContext context, AdminOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);

        var address = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var isLoginAttempt = HttpMethods.IsPost(context.Request.Method)
            && (context.Request.Path.StartsWithSegments(AdminAuthentication.LoginPath)
                || context.Request.Path.StartsWithSegments(ConsoleLinkPath));
        var window = TimeSpan.FromMinutes(1);

        return isLoginAttempt
            ? RateLimitPartition.GetFixedWindowLimiter(
                address + LoginSuffix,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, options.LoginRequestsPerMinute),
                    Window = window,
                    QueueLimit = 0,
                })
            : RateLimitPartition.GetFixedWindowLimiter(
                address + PagesSuffix,
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = Math.Max(1, options.PageRequestsPerMinute),
                    Window = window,
                    QueueLimit = 0,
                });
    }

    /// <summary>Ответ за пределом лимита: статус 429 и короткий текст на русском.</summary>
    public static async ValueTask OnRejected(OnRejectedContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        context.HttpContext.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        context.HttpContext.Response.ContentType = "text/plain; charset=utf-8";
        await context.HttpContext.Response.WriteAsync(
            "Слишком много запросов. Подождите минуту и попробуйте снова.",
            cancellationToken);
    }
}
