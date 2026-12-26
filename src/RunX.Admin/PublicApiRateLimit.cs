using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Routing;
using System.Threading.RateLimiting;

namespace RunX.Admin;

/// <summary>
/// Ограничение скорости публичных маршрутов: отдельное фиксированное окно на минуту для запросов
/// статуса и для регистраций. Адрес берётся из соединения, а не из заголовков, которые клиент
/// подделывает. За пределом лимита маршрут отвечает JSON-ошибкой, а не текстом панели.
/// </summary>
public static class PublicApiRateLimit
{
    /// <summary>Имя политики для <c>RequireRateLimiting</c>: запросы статуса.</summary>
    public const string StatusPolicyName = "runx-public-status";

    /// <summary>Имя политики для <c>RequireRateLimiting</c>: регистрации.</summary>
    public const string RegisterPolicyName = "runx-public-register";

    private const string StatusSuffix = "|public-status";
    private const string RegisterSuffix = "|public-register";
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    /// <summary>Создаёт функцию разбиения по адресу для запросов статуса.</summary>
    public static Func<HttpContext, RateLimitPartition<string>> CreateStatusPartitioner(PublicApiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return context => Partition(context, StatusSuffix, options.StatusRequestsPerMinute);
    }

    /// <summary>Создаёт функцию разбиения по адресу для регистраций.</summary>
    public static Func<HttpContext, RateLimitPartition<string>> CreateRegisterPartitioner(PublicApiOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return context => Partition(context, RegisterSuffix, options.RegistrationsPerMinute);
    }

    /// <summary>
    /// Ответ за пределом лимита: публичные маршруты получают статус 429 и JSON с кодом
    /// <c>rate_limited</c>, остальные запросы обрабатывает обработчик панели.
    /// </summary>
    public static async ValueTask OnRejected(OnRejectedContext context, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);

        var http = context.HttpContext;
        var policy = http.GetEndpoint()?.Metadata.GetMetadata<EnableRateLimitingAttribute>()?.PolicyName;
        if (policy is not (StatusPolicyName or RegisterPolicyName))
        {
            await AdminRateLimit.OnRejected(context, cancellationToken);
            return;
        }

        http.Response.StatusCode = StatusCodes.Status429TooManyRequests;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.ContentType = "application/json; charset=utf-8";
        await http.Response.WriteAsync(
            JsonSerializer.Serialize(PublicApiErrors.Failure(PublicApiErrors.RateLimited), PublicApiJson.Writing),
            cancellationToken);
    }

    private static RateLimitPartition<string> Partition(HttpContext context, string suffix, int permitLimit)
    {
        ArgumentNullException.ThrowIfNull(context);

        var address = context.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            address + suffix,
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = Math.Max(1, permitLimit),
                Window = Window,
                QueueLimit = 0,
            });
    }
}
