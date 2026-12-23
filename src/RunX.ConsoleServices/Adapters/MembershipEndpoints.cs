using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Проверка членства на сервере <c>capi.lp1.op2.nintendo.net</c>: консоль спрашивает
/// подписку аккаунта при загрузке, на странице профиля и перед онлайн-функциями.
/// Маршруты добавляются при настройке <c>ConsoleServices:MembershipActive</c> (по умолчанию
/// включена): с ней запрос получает заглушка с 404 из <see cref="PendingServiceEndpoints"/>.
/// Токен доступа не проверяется: о подписке RunX отвечает для любого аккаунта одинаково.
/// </summary>
internal static class MembershipEndpoints
{
    /// <summary>Имя сервера проверки членства.</summary>
    public const string Host = "capi.lp1.op2.nintendo.net";

    /// <summary>Состояние подписки аккаунта.</summary>
    public const string MembershipPath = "/v1/users/{id}/membership";

    /// <summary>Список подписок аккаунта.</summary>
    public const string MembershipsPath = "/v1/users/{id}/memberships";

    /// <summary>Добавляет маршруты проверки членства.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapGet(MembershipPath, GetAsync).RequireHost(Host);
        group.MapGet(MembershipsPath, GetAsync).RequireHost(Host);
    }

    private static IResult GetAsync(TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(clock);
        return ConsoleResponses.Json(Membership.Active(clock.GetUtcNow()));
    }
}
