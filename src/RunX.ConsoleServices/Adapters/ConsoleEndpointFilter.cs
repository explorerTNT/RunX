using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Общий фильтр конечных точек служб консоли: превращает отказ разбора запроса в ответ 400
/// с ошибкой протокола и пишет в журнал на уровне Debug только метод, путь и код ответа.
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

        var request = context.HttpContext.Request;
        try
        {
            var result = await next(context);
            Log(request, result is IStatusCodeHttpResult { StatusCode: int statusCode } ? statusCode : StatusCodes.Status200OK);
            return result;
        }
        catch (ConsoleRequestException exception)
        {
            Log(request, StatusCodes.Status400BadRequest);
            return ConsoleResponses.Error(exception.Code, exception.Message);
        }
    }

    private void Log(HttpRequest request, int statusCode) =>
        _logger.LogDebug("HTTP {Method} {Path}: {StatusCode}", request.Method, request.Path, statusCode);
}
