using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Службы, формат ответов которых ещё не выяснен: виртуальные игровые карты, новости,
/// приложение Nintendo Switch Online, канал уведомлений магазина и параметр QR-кода
/// профиля. Каждый запрос получает тот же пустой 404, что и раньше, но проходит через
/// общий фильтр: на уровне Debug в журнал попадает структура запроса (имена параметров
/// без значений), по которой выясняется формат. Собственные маршруты служб, например
/// проверки членства, точнее и выигрывают у заглушки.
/// </summary>
internal static class PendingServiceEndpoints
{
    /// <summary>Имена серверов с невыясненным форматом.</summary>
    public static readonly string[] Hosts =
    [
        MembershipEndpoints.Host,
        "gw.hac.lp1.vermillion.srv.nintendo.net",
        "bcat-topics-lp1.cdn.nintendo.net",
        "bcat-list-lp1.cdn.nintendo.net",
        "bcat-data-lp1.cdn.nintendo.net",
        "bcat-web-lp1.cdn.nintendo.net",
        "lp1.nso.nintendo.net",
        "hac.lp1.savanna.srv.nintendo.net",
    ];

    private static readonly string[] Methods = ["GET", "POST", "PUT", "PATCH", "DELETE", "HEAD"];

    /// <summary>Параметр QR-кода профиля на сервере аккаунтов.</summary>
    public const string QrCodePath = "/api/1.0.0/users/{id}/qrcode_param";

    /// <summary>Добавляет маршруты-заглушки.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapMethods(QrCodePath, Methods, NotFoundAsync).RequireHost(AccountsEndpoints.Host);
        group.MapMethods("/{**path}", Methods, NotFoundAsync).RequireHost(Hosts);
    }

    private static IResult NotFoundAsync() => Results.NotFound();
}
