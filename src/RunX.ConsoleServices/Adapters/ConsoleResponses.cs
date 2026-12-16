using Microsoft.AspNetCore.Http;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>Ответы служб консоли: JSON без кеширования и ошибка протокола с кодом 400.</summary>
public static class ConsoleResponses
{
    /// <summary>JSON-ответ с кодом 200 и запретом кеширования.</summary>
    public static IResult Json(object body)
    {
        ArgumentNullException.ThrowIfNull(body);
        return new ConsoleJsonResult(body, StatusCodes.Status200OK);
    }

    /// <summary>JSON-ответ с заданным кодом состояния и запретом кеширования.</summary>
    public static IResult Json(object body, int statusCode) => new ConsoleJsonResult(body, statusCode);

    /// <summary>Ответ 400 с ошибкой протокола dauth или aauth.</summary>
    public static IResult Error(string code, string message) =>
        new ConsoleJsonResult(new ErrorResponse([new ConsoleError(code, message)]), StatusCodes.Status400BadRequest);

    /// <summary>Отказ с кодом состояния и телом: его превращает в ответ общий фильтр конечных точек.</summary>
    public static ConsoleStatusException Reject(int statusCode, object body) => new(statusCode, body);
}
