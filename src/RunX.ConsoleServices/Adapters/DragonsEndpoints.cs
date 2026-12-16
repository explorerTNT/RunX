using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты dragons (лицензии). Тела запросов не читаются: идентификаторы лицензий и
/// сертификаты консоли RunX не нужны. Главный ответ: пустой 200 на <c>elicenses/exercise</c>:
/// код 404 на нём консоль трактует как отсутствие права на онлайн.
/// </summary>
/// <remarks>
/// Явные маршруты выбираются по пути. Остальные POST и PUT отвечают пустым 200 только
/// для имён серверов dragons: запись на любой путь отняла бы 404 у остальных модулей хоста.
/// </remarks>
internal static class DragonsEndpoints
{
    private static readonly string[] Versions = ["v1", "v2"];

    /// <summary>Имена серверов dragons, для которых неизвестные POST и PUT получают пустой 200.</summary>
    public static readonly string[] Hosts =
    [
        "dragons.hac.lp1.dragons.nintendo.net",
        "dragonst.hac.lp1.dragons.nintendo.net",
        "tigers.hac.lp1.dragons.nintendo.net",
    ];

    /// <summary>Добавляет маршруты dragons.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        foreach (var version in Versions)
        {
            group.MapPost($"/{version}/elicenses/exercise", ExerciseAsync);
            group.MapGet($"/{version}/elicenses/migration_state", MigrationStateAsync);
            group.MapPost($"/{version}/elicense_archives/publish", PublishArchivesAsync);
            group.MapPost($"/{version}/rights/publish_device_linked_elicenses", PublishElicensesAsync);
        }

        // Выдача пары идентификатора и пароля устройства для канала уведомлений (без пары в теле запроса)
        // и вторая запись того же идентификатора (PUT). Успех обязан быть объектом JSON,
        // иначе консоль считает устройство незарегистрированным.
        group.MapPost("/v2/penne_id", IssuePenneIdAsync).RequireHost(Hosts);
        group.MapPut("/v2/penne_id", RegisterPenneIdAsync).RequireHost(Hosts);
        group.Map("/{**path}", FallbackAsync).RequireHost(Hosts);
    }

    // Пустой ответ 200: консоль считает право на онлайн полученным.
    private static IResult ExerciseAsync() => Results.Empty;

    private static IResult MigrationStateAsync() => ConsoleResponses.Json(DragonsResponses.MigrationState());

    private static IResult PublishArchivesAsync() => ConsoleResponses.Json(DragonsResponses.EmptyElicenseArchives());

    private static IResult PublishElicensesAsync() => ConsoleResponses.Json(DragonsResponses.EmptyElicenses());

    // Новая пара идентификатора и пароля: она же принимается каналом уведомлений. Тело не читается.
    private static IResult IssuePenneIdAsync(PenneRegistrationService registrations)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        return ConsoleResponses.Json(registrations.NewPair());
    }

    // Пустой объект: пароль консоль придумывает сама, сервер ничего секретного не возвращает. Тело не читается.
    private static IResult RegisterPenneIdAsync() => ConsoleResponses.Json(new object());

    // Неизвестный маршрут dragons: POST и PUT получают пустой 200, остальные методы 404.
    private static IResult FallbackAsync(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method)
            ? Results.Empty
            : Results.NotFound();
}
