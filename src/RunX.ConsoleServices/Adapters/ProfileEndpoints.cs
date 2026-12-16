using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты профиля сервера аккаунтов на имени <c>api.accounts.nintendo.com</c>: сведения
/// об аккаунте RunX по токену доступа издателя Accounts. Подпись токена не проверяется,
/// разбирается полезная нагрузка; чужой или отключённый аккаунт получает 401.
/// </summary>
internal static class ProfileEndpoints
{
    /// <summary>Путь профиля владельца токена.</summary>
    public const string MePath = "/2.0.0/users/me";

    /// <summary>Путь профиля по идентификатору.</summary>
    public const string UserPath = "/2.0.0/users/{id}";

    /// <summary>Добавляет маршруты профиля.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapGet(MePath, MeAsync);
        group.MapGet(UserPath, UserAsync);
    }

    private static async Task<IResult> MeAsync(HttpContext context, AccountProfileService profiles, CancellationToken cancellationToken) =>
        ConsoleBearer.Read(context.Request) is { } token && await profiles.FindAsync(token, cancellationToken) is { } profile
            ? ConsoleResponses.Json(profile)
            : Unauthorized();

    private static async Task<IResult> UserAsync(string id, HttpContext context, AccountProfileService profiles, CancellationToken cancellationToken) =>
        ConsoleBearer.Read(context.Request) is { } token && await profiles.FindAsync(token, id, cancellationToken) is { } profile
            ? ConsoleResponses.Json(profile)
            : Unauthorized();

    private static IResult Unauthorized() => ConsoleResponses.Json(AccountOAuthError.Token(), StatusCodes.Status401Unauthorized);
}
