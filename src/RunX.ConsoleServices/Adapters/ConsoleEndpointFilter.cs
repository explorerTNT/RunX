using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Общий фильтр конечных точек служб консоли: превращает отказ разбора запроса в ответ 400
/// с ошибкой протокола, отказ службы в ответ с её кодом и телом и пишет в журнал на уровне
/// Debug метод, имя сервера, путь, код ответа и структуру запроса. Значения параметров пути
/// (идентификаторы пользователей и аккаунтов устройства) заменяются именами параметров
/// маршрута. Структура запроса описывается именами параметров без значений: что именно
/// записывается, см. <see cref="ConsoleRequestShape"/>. Ниже уровня Debug тело не читается.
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
        // Тело запоминается, только когда структура запроса нужна журналу: иначе поток не трогается.
        var shape = _logger.IsEnabled(LogLevel.Debug);
        if (shape)
        {
            httpContext.Request.EnableBuffering();
        }

        try
        {
            var result = await next(context);
            await LogAsync(httpContext, result is IStatusCodeHttpResult { StatusCode: int statusCode } ? statusCode : StatusCodes.Status200OK, shape);
            return result;
        }
        catch (ConsoleRequestException exception)
        {
            await LogAsync(httpContext, StatusCodes.Status400BadRequest, shape);
            return ConsoleResponses.Error(exception.Code, exception.Message);
        }
        catch (ConsoleStatusException exception)
        {
            await LogAsync(httpContext, exception.StatusCode, shape);
            return new ConsoleJsonResult(exception.Body, exception.StatusCode);
        }
    }

    private async Task LogAsync(HttpContext httpContext, int statusCode, bool shape)
    {
        var request = httpContext.Request;
        if (!shape)
        {
            _logger.LogDebug("HTTP {Method} {Path}: {StatusCode}", request.Method, ConsoleRoutePath.Template(httpContext), statusCode);
            return;
        }

        _logger.LogDebug(
            "HTTP {Method} {Host} {Path}: {StatusCode}; {Shape}",
            request.Method,
            request.Headers.Host.ToString(),
            Mask(ConsoleRoutePath.Template(httpContext)),
            statusCode,
            await ConsoleRequestShape.DescribeAsync(request));
    }

    // В пути без маршрута (заглушки с подстановочным параметром) идентификатор не скрыт именем параметра:
    // шестнадцатеричные последовательности от восьми знаков заменяются, как значения параметров маршрута.
    private static string Mask(string path) => System.Text.RegularExpressions.Regex.Replace(path, "[0-9a-fA-F]{8,}", "#");
}
