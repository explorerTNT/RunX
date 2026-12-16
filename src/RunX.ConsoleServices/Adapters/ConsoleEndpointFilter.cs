using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Общий фильтр конечных точек служб консоли: превращает отказ разбора запроса в ответ 400
/// с ошибкой протокола, отказ службы в ответ с её кодом и телом и пишет в журнал на уровне
/// Debug только метод, путь и код ответа. Значения параметров пути (идентификаторы
/// пользователей и аккаунтов устройства) заменяются именами параметров маршрута.
/// Тела и заголовки запросов консоли в журнал не попадают.
/// </summary>
public sealed class ConsoleEndpointFilter : IEndpointFilter
{
    /// <summary>Категория журнала запросов служб консоли.</summary>
    public const string Category = "RunX.ConsoleServices.Requests";

    private readonly ILogger _logger;

    /// <summary>Создаёт фильтр с журналом категории <see cref="Category"/>.</summary>
    public ConsoleEndpointFilter(ILoggerFactory loggerFactory)
    {
        ArgumentNullException.ThrowIfNull(loggerFactory);
        _logger = loggerFactory.CreateLogger(Category);
    }

    /// <inheritdoc />
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        var httpContext = context.HttpContext;
        try
        {
            var result = await next(context);
            Log(httpContext, result is IStatusCodeHttpResult { StatusCode: int statusCode } ? statusCode : StatusCodes.Status200OK);
            return result;
        }
        catch (ConsoleRequestException exception)
        {
            Log(httpContext, StatusCodes.Status400BadRequest);
            return ConsoleResponses.Error(exception.Code, exception.Message);
        }
        catch (ConsoleStatusException exception)
        {
            Log(httpContext, exception.StatusCode);
            return new ConsoleJsonResult(exception.Body, exception.StatusCode);
        }
    }

    private void Log(HttpContext httpContext, int statusCode) =>
        _logger.LogDebug(
            "HTTP {Method} {Path}: {StatusCode}",
            httpContext.Request.Method,
            ConsoleRoutePath.Template(httpContext),
            statusCode);
}
