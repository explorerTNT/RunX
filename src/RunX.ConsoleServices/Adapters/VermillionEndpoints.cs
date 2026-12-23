using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;
using RunX.ConsoleServices.Ports;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Vermillion: службы устройства и аккаунта для игр. Splatoon 3 спрашивает их по JSON до всякого NPLN,
/// и неверный ответ не даёт игре дойти до тенанта: без идентификатора устройства она крутится в настройке,
/// без признака онлайн-лицензии остаётся в холле с ошибкой связи, а 404 на прочем разделе аккаунта
/// перезапускает всю настройку с новым идентификатором канала.
/// </summary>
internal static partial class VermillionEndpoints
{
    public const string Host = "gw.hac.lp1.vermillion.srv.nintendo.net";

    [GeneratedRegex("did:([0-9A-Fa-f]+)", RegexOptions.CultureInvariant)]
    private static partial Regex DeviceIdPattern();

    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);
        group.MapPost("/v1/devices/initialize", NoContentAsync).RequireHost(Host);
        group.MapPut("/v1/devices/penne-id", NoContentAsync).RequireHost(Host);
        group.MapGet("/v1/devices/vermillion-device-id", DeviceIdAsync).RequireHost(Host);
        group.MapGet("/v1/accounts/config", AccountConfigAsync).RequireHost(Host);
        group.MapGet("/v1/accounts/{**section}", AccountSectionAsync).RequireHost(Host);
        group.Map("/{**path}", FallbackAsync).RequireHost(Host);
    }

    // Тело запроса не читается: серверу не нужно то, что консоль регистрирует.
    private static IResult NoContentAsync() => Results.StatusCode(StatusCodes.Status204NoContent);

    private static IResult DeviceIdAsync(HttpContext context, IConsoleDigest digest)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(digest);
        var agent = context.Request.Headers.UserAgent.ToString();
        var deviceAccountId = DeviceIdPattern().Match(agent) is { Success: true } match ? match.Groups[1].Value : null;
        return ConsoleResponses.Json(VermillionResponses.DeviceId(VermillionDeviceId.Derive(deviceAccountId, digest)));
    }

    private static IResult AccountConfigAsync() => ConsoleResponses.Json(VermillionResponses.AccountConfig());

    private static IResult AccountSectionAsync() => ConsoleResponses.Json(VermillionResponses.EmptyAccountSection());

    // Неизвестный маршрут Vermillion: запись принимается без содержимого, чтение остаётся без ответа.
    private static IResult FallbackAsync(HttpContext context) =>
        HttpMethods.IsPost(context.Request.Method) || HttpMethods.IsPut(context.Request.Method)
            ? Results.StatusCode(StatusCodes.Status204NoContent)
            : Results.NotFound();
}
