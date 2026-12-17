/*
 * Copyright (c) 2026 RunX Network contributors
 *
 * This program is free software; you can redistribute it and/or modify it
 * under the terms of the GNU General Public License, version 3, as
 * published by the Free Software Foundation.
 *
 * This program is distributed in the hope that it will be useful, but WITHOUT
 * ANY WARRANTY; without even the implied warranty of MERCHANTABILITY or
 * FITNESS FOR A PARTICULAR PURPOSE.  See the GNU General Public License for
 * more details.
 *
 * You should have received a copy of the GNU General Public License
 * along with this program.  If not, see <http://www.gnu.org/licenses/>.
 */
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using System.Text;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Канал уведомлений (Penne): регистрация консоли. Тела запросов читаются только чтобы узнать
/// идентификатор и пароль пары либо токен аккаунта при связывании; в журнал они не попадают.
/// </summary>
internal static class PenneEndpoints
{
    /// <summary>
    /// Имя сервера магазина. В нём консоль записывает придуманный ею идентификатор устройства
    /// для канала уведомлений; вторая запись того же идентификатора идёт в dragons.
    /// </summary>
    public const string ShopHost = "beach.hac.lp1.eshop.nintendo.net";

    public static readonly string[] Hosts =
    [
        "god.hac.lp1.penne.srv.nintendo.net",
        "val.hac.penne.srv.nintendo.net",
        "val.hac.lp1.penne.srv.nintendo.net",
    ];

    private static readonly ConsoleRequests Body = new("0000");

    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapPost("/v1/devices/{device}/penne_id/register", RegisterDeviceAsync).RequireHost(ShopHost);
        group.MapPost("/v1/penne_ids", PairAsync).RequireHost(Hosts);
        group.MapPost("/v1/immigrate", ImmigrateAsync).RequireHost(Hosts);
        group.MapPost("/v1/accounts/{account}/notification_tokens", TokenAsync).RequireHost(Hosts);
        group.MapPost("/v1/accounts/{account}/links", LinkAsync).RequireHost(Hosts);
        // Обновление связи после привязки аккаунта: консоль шлёт PATCH к тому же ресурсу, ответ тот же.
        group.MapPatch("/v1/accounts/{account}/links", LinkAsync).RequireHost(Hosts);
        group.MapDelete("/v1/accounts/{account}/links", UnlinkAsync).RequireHost(Hosts);
        group.MapPost("/v1/links", LinkAsync).RequireHost(Hosts);
        group.MapDelete("/v1/accounts/{account}", RevokeAsync).RequireHost(Hosts);
        group.MapPost("/v1/frontlines", FrontlinesAsync).RequireHost(Hosts);
        // Адрес канала консоль запрашивает методом GET.
        group.MapGet("/v1/frontlines", FrontlinesAsync).RequireHost(Hosts);
        group.MapPost("/v1/login_tickets", TicketAsync).RequireHost(Hosts);
        group.MapPost("/", FrontlineAsync).RequireHost(PenneRegistrationService.FrontlineHost);
    }

    // Запись идентификатора устройства в магазине. Ответ обязан быть успехом с объектом JSON:
    // после отказа консоль считает устройство незарегистрированным и заводит идентификатор заново.
    // Пароль консоль придумывает сама, сервер ничего секретного не возвращает. Тело не читается.
    private static IResult RegisterDeviceAsync() => ConsoleResponses.Json(new object());

    private static IResult PairAsync(PenneRegistrationService registrations)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        return ConsoleResponses.Json(registrations.NewPair());
    }

    // Переселение регистрации не поддерживается: консоль продолжает с новой парой.
    private static IResult ImmigrateAsync() => ConsoleResponses.Json(new object(), StatusCodes.Status404NotFound);

    // Токен выдаётся для любого непустого идентификатора. Строгая проверка проверена на консоли
    // и отвергнута: после отказа 401 консоль не заводит новую пару, а возвращает ошибку 2154-5401.
    // В аккаунтных запросах поле называется penne_id.
    private static async Task<IResult> TokenAsync(
        HttpContext context,
        PenneRegistrationService registrations,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registrations);
        var json = await ReadObjectAsync(context, cancellationToken);
        return Identifier(json) is { Length: > 0 }
            ? ConsoleResponses.Json(registrations.NewToken())
            : ConsoleResponses.Json(PenneDenial.Unauthorized, StatusCodes.Status401Unauthorized);
    }

    private static async Task<IResult> LinkAsync(
        HttpContext context,
        PenneRegistrationService registrations,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        string? token = null;
        try
        {
            var json = Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken));
            token = json.TryGetProperty("nsa_id_token", out var value) && value.ValueKind == JsonValueKind.String
                ? value.GetString()
                : null;
        }
        catch (ConsoleRequestException)
        {
            // Тело не разобралось: связь всё равно выдаётся с новым идентификатором.
        }
        return ConsoleResponses.Json(registrations.LinkFor(token));
    }

    private static IResult RevokeAsync() => ConsoleResponses.Json(PenneResult.Ok);

    // Снятие связи с аккаунтом: ответ тот же, что у связывания, идентификатор новый.
    private static IResult UnlinkAsync(PenneRegistrationService registrations)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        return ConsoleResponses.Json(registrations.LinkFor(null));
    }

    private static IResult FrontlinesAsync(PenneRegistrationService registrations, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        ArgumentNullException.ThrowIfNull(clock);
        return ConsoleResponses.Json(new PenneFrontlines(clock.GetUtcNow().ToUnixTimeSeconds(), PenneRegistrationService.FrontlineHost, PenneConnectionParams.Default));
    }

    // Билет выдаётся для любой непустой пары: отказ консоль не преобразует в новую пару (см. токен).
    private static async Task<IResult> TicketAsync(
        HttpContext context,
        PenneRegistrationService registrations,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(registrations);
        var json = await ReadObjectAsync(context, cancellationToken);
        if (Identifier(json) is not { Length: > 0 } || StringProperty(json, "password") is not { Length: > 0 })
        {
            return ConsoleResponses.Json(PenneDenial.Unauthorized, StatusCodes.Status401Unauthorized);
        }

        var ticket = registrations.NewTicket();
        context.Response.Headers[PenneLoginTicket.TtlHeader] = ((long)PenneLoginTicket.Lifetime.TotalSeconds).ToString(System.Globalization.CultureInfo.InvariantCulture);
        return ConsoleResponses.Json(ticket);
    }

    // Наибольшая длина тела с парой: пара занимает меньше двухсот байтов.
    private const int MaxPairBodyLength = 4096;

    // Тело читается как объект JSON независимо от заголовка Content-Type: какой заголовок ставит
    // консоль, неизвестно, а ложный отказ заставил бы её заводить новую пару при каждом обращении.
    // Не разобралось, не объект или слишком длинное: считается пустым.
    private static async Task<JsonElement?> ReadObjectAsync(HttpContext context, CancellationToken cancellationToken)
    {
        try
        {
            using var reader = new StreamReader(context.Request.Body, Encoding.UTF8, detectEncodingFromByteOrderMarks: true, bufferSize: 1024, leaveOpen: true);
            var buffer = new char[MaxPairBodyLength + 1];
            var read = await reader.ReadBlockAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
            return read <= MaxPairBodyLength ? Body.RequireObject(Body.ParseJson(new string(buffer, 0, read))) : null;
        }
        catch (Exception exception) when (exception is ConsoleRequestException or IOException or ArgumentException or InvalidOperationException or JsonException)
        {
            return null;
        }
    }

    // Идентификатор пары: прошивка пишет его как id в запросе билета и как penne_id в аккаунтных запросах.
    private static string? Identifier(JsonElement? json) => StringProperty(json, "id") ?? StringProperty(json, "penne_id");

    private static string? StringProperty(JsonElement? json, string name) =>
        json is { ValueKind: JsonValueKind.Object } body
        && body.TryGetProperty(name, out var value)
        && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    // Долговременное соединение: сервер пока держит его открытым и ничего не отправляет.
    // Обрыв сразу после открытия консоль считает ошибкой канала, поэтому ждём закрытия со стороны консоли.
    private static async Task FrontlineAsync(HttpContext context, CancellationToken cancellationToken)
    {
        context.Response.ContentType = "application/octet-stream";
        context.Response.StatusCode = StatusCodes.Status200OK;
        await context.Response.StartAsync(cancellationToken);
        // Явный сброс: заголовки уходят консоли сразу, а не с первым кадром, которого пока нет.
        await context.Response.Body.FlushAsync(cancellationToken);
        using var limit = new CancellationTokenSource(TimeSpan.FromHours(1));
        using var waiting = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, limit.Token);
        try
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, waiting.Token);
        }
        catch (OperationCanceledException)
        {
            // Консоль закрыла соединение или истёк час: ответ уже начат, просто завершаем.
        }
    }
}
