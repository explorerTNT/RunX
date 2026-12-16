using Microsoft.AspNetCore.Http;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Общие шаги маршрутов BaaS: отказ разбора тела получает формат ошибок BaaS, а не dauth,
/// а отсутствующий пользователь получает ошибку «ресурс не найден».
/// </summary>
internal static class BaasGuard
{
    /// <summary>Выполняет обработчик и превращает отказ разбора тела в ответ 400 с ошибкой BaaS.</summary>
    public static async Task<IResult> RunAsync(HttpContext context, Func<Task<IResult>> action)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(action);
        try
        {
            return await action();
        }
        catch (Exception exception) when (exception is ConsoleRequestException or FormatException)
        {
            throw ConsoleResponses.Reject(400, BaasErrorBody.InvalidParameters(ConsoleRoutePath.Template(context)));
        }
    }

    /// <summary>Отказ 404: ресурс по этому пути не найден.</summary>
    public static ConsoleStatusException NotFound(HttpContext context) =>
        ConsoleResponses.Reject(404, BaasErrorBody.NotFound(ConsoleRoutePath.Template(context)));

    /// <summary>Отказ 400 с кодом <c>invalid_params</c>.</summary>
    public static ConsoleStatusException Invalid(HttpContext context) =>
        ConsoleResponses.Reject(400, BaasErrorBody.InvalidParameters(ConsoleRoutePath.Template(context)));
}
