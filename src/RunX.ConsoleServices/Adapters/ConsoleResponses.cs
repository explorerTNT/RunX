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

    /// <summary>Ответ 400 с ошибкой протокола dauth или aauth.</summary>
    public static IResult Error(string code, string message) =>
        new ConsoleJsonResult(new ErrorResponse([new ConsoleError(code, message)]), StatusCodes.Status400BadRequest);
}
