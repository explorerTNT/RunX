using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Наборы ключей: <c>GET /keys</c> отдаёт JWKS с открытым ключом модуля. По этому адресу
/// консоль проверяет подпись токенов dauth и aauth; идентификатор ключа в наборе совпадает
/// с <c>kid</c> заголовка токена.
/// </summary>
internal static class CertificateEndpoints
{
    /// <summary>Путь набора ключей.</summary>
    public const string KeysPath = "/keys";

    /// <summary>Добавляет маршруты наборов ключей.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapGet(KeysPath, KeysAsync);
    }

    private static IResult KeysAsync(JsonWebKeySet keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return ConsoleResponses.Json(keys);
    }
}
