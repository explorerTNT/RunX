using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Путь запроса для журнала и тела ошибки: литеральные сегменты берутся из запроса,
/// а значения параметров маршрута (идентификаторы пользователей и аккаунтов устройства)
/// заменяются именами параметров.
/// </summary>
public static class ConsoleRoutePath
{
    /// <summary>Возвращает путь запроса со скрытыми значениями параметров маршрута.</summary>
    public static string Template(HttpContext httpContext)
    {
        ArgumentNullException.ThrowIfNull(httpContext);

        var path = httpContext.Request.Path.Value ?? "/";
        if (httpContext.GetEndpoint() is not RouteEndpoint endpoint)
        {
            return path;
        }

        var pattern = endpoint.RoutePattern.PathSegments;
        var actual = path.Split('/', StringSplitOptions.RemoveEmptyEntries);
        string[] display = new string[actual.Length];
        for (var index = 0; index < actual.Length; index++)
        {
            display[index] = index < pattern.Count && HasParameter(pattern[index]) ? ParameterName(pattern[index]) : actual[index];
        }

        return "/" + string.Join('/', display);
    }

    // Параметр маршрута скрывается, только если он не catch-all: неизвестные маршруты dragons
    // диагностически важны целиком, а идентификаторов не содержат.
    private static bool HasParameter(RoutePatternPathSegment segment) =>
        segment.Parts.Any(part => part is RoutePatternParameterPart { IsCatchAll: false });

    private static string ParameterName(RoutePatternPathSegment segment) =>
        "{" + string.Join(",", segment.Parts.OfType<RoutePatternParameterPart>().Select(part => part.Name)) + "}";
}
