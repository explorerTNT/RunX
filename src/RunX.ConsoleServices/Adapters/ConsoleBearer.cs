using Microsoft.AspNetCore.Http;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Токен доступа из заголовка <c>Authorization: Bearer ...</c>. Значение заголовка
/// в журнал не пишется и возвращается только для разбора.
/// </summary>
public static class ConsoleBearer
{
    private const string Scheme = "Bearer ";

    /// <summary>Возвращает токен из заголовка или null, если заголовка нет или схема другая.</summary>
    public static string? Read(HttpRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        var header = request.Headers.Authorization.ToString();
        return header.StartsWith(Scheme, StringComparison.OrdinalIgnoreCase) && header.Length > Scheme.Length
            ? header[Scheme.Length..].Trim()
            : null;
    }
}
