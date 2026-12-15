using System.Globalization;
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты aauth: токен приложения и время сервера. Маршруты выбираются по пути, заголовок
/// Host не проверяется. Сертификат и токен устройства из запроса не проверяются и не читаются:
/// RunX не проверяет лицензию на игру. Поля <c>auth_type</c> и <c>media_type</c> не нужны:
/// ответ от них не зависит.
/// </summary>
internal static class AauthEndpoints
{
    private const string InvalidParameterCode = "0118";
    private const string PlainTextContentType = "text/plain; charset=utf-8";

    private static readonly ConsoleRequests Body = new(InvalidParameterCode);

    // Все версии запроса токена приложения имеют одну форму, отличаются только путём.
    private static readonly string[] TokenPaths =
    [
        "/v1/application_auth_token",
        "/v2-44cd4221f90742b5f37a4948b37dacf024d0bb14dde86db0af20ec300a36a0fe/application_auth_token",
        "/v3/application_auth_token",
        "/v4/application_auth_token",
        "/v5/application_auth_token",
    ];

    /// <summary>Заголовок с временем сервера в миллисекундах Unix.</summary>
    public const string UnixTimeHeader = "X-NINTENDO-UNIXTIME";

    /// <summary>Заголовок с внешним адресом клиента.</summary>
    public const string GlobalIpHeader = "X-NINTENDO-GLOBAL-IP";

    /// <summary>Добавляет маршруты aauth.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapGet("/v1/time", TimeAsync);
        foreach (var path in TokenPaths)
        {
            group.MapPost(path, ApplicationTokenAsync);
        }
    }

    private static async Task<IResult> ApplicationTokenAsync(
        HttpContext context,
        AauthTokenService tokens,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        var form = await Body.ReadFormAsync(context, cancellationToken);
        var token = tokens.IssueApplicationToken(Body.RequireString(form, "application_id"), Body.RequireString(form, "application_version"));
        return ConsoleResponses.Json(new ApplicationTokenResponse(token.ExpiresIn, token.Token, [], ConsoleIdentity.FreePlayPolicy));
    }

    // Тело: две строки, время сервера в миллисекундах Unix и внешний адрес клиента.
    private static IResult TimeAsync(HttpContext context, TimeProvider clock)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(clock);

        var unixTime = clock.GetUtcNow().ToUnixTimeMilliseconds().ToString(CultureInfo.InvariantCulture);
        var address = context.Connection.RemoteIpAddress is { } remote ? FormatAddress(remote) : string.Empty;
        context.Response.Headers[UnixTimeHeader] = unixTime;
        context.Response.Headers[GlobalIpHeader] = address;
        context.Response.Headers.CacheControl = "no-store";
        return Results.Text(unixTime + "\n" + address, PlainTextContentType);
    }

    // IPv4 в IPv6-записи (::ffff:a.b.c.d) показывается как обычный IPv4.
    private static string FormatAddress(IPAddress address) =>
        address.IsIPv4MappedToIPv6 ? address.MapToIPv4().ToString() : address.ToString();
}
