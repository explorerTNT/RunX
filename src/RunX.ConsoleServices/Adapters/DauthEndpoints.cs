using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты dauth: запрос вызова, токены устройства и edge-токены. Маршруты выбираются по пути:
/// заголовок Host остаётся именем Nintendo, потому что модуль консоли заменяет имя только
/// в соединении. Версии API v5-v7 принимают форму, v8 принимает JSON.
/// </summary>
/// <remarks>
/// Поле <c>mac</c> не проверяется: для него нужны ключи консоли, которые RunX не использует.
/// Обязательны только поля, которые нужны серверу: вызов и идентификаторы клиентов. Значения
/// полей в журнал не пишутся.
/// </remarks>
internal static class DauthEndpoints
{
    private const string InvalidParameterCode = "0014";
    private const string ChallengeExpiredCode = "0015";
    private const string ChallengeExpiredMessage = "The challenge has expired.";

    private static readonly ConsoleRequests Body = new(InvalidParameterCode);
    private static readonly string[] FormVersions = ["v5", "v6", "v7"];

    /// <summary>Добавляет маршруты dauth.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        foreach (var version in FormVersions)
        {
            group.MapPost($"/{version}/challenge", ChallengeAsync);
            group.MapPost($"/{version}/device_auth_token", DeviceTokenAsync);
            group.MapPost($"/{version}/edge_token", EdgeTokenAsync);
        }

        group.MapPost("/v8/challenge", ChallengeAsync);
        group.MapPost("/v8/device_auth_tokens", DeviceTokensAsync);
        // Консоль вызывает имя во множественном числе; единственное число оставлено для прежних прошивок.
        group.MapPost("/v8/edge_tokens", EdgeTokensAsync);
        group.MapPost("/v8/edge_token", EdgeTokensAsync);
    }

    // Из тела нужен только факт наличия key_generation: вызов от него не зависит.
    private static async Task<IResult> ChallengeAsync(
        HttpContext context,
        DauthChallengeService challenges,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(challenges);

        if (context.Request.HasJsonContentType())
        {
            Body.RequireProperty(Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken)), "key_generation");
        }
        else
        {
            Body.RequireString(await Body.ReadFormAsync(context, cancellationToken), "key_generation");
        }

        var challenge = await challenges.CreateAsync(cancellationToken);
        return ConsoleResponses.Json(new DauthChallengeResponse(challenge.Encoded, challenge.EncodedData));
    }

    private static async Task<IResult> DeviceTokensAsync(
        HttpContext context,
        DauthChallengeService challenges,
        DauthTokenService tokens,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        var json = Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken));

        // Сначала разбираются все нужные поля, затем проверяется вызов: у отсутствующего поля
        // и у неизвестного вызова разные коды ошибок.
        var challenge = Body.RequireString(json, "challenge");
        var requests = Body.RequireArray(json, "token_requests");
        await RequireValidChallengeAsync(challenges, challenge, cancellationToken);

        var ist = Body.OptionalBool(json, "ist");
        var results = new List<DeviceTokenResult>();
        foreach (var request in requests.EnumerateArray())
        {
            var clientId = Body.RequireString(Body.RequireObject(request), "client_id");
            var token = tokens.IssueDeviceToken(clientId, ist);
            results.Add(new DeviceTokenResult(clientId, token.Token, token.ExpiresIn));
        }

        return ConsoleResponses.Json(new DeviceTokenResults(results));
    }

    private static async Task<IResult> DeviceTokenAsync(
        HttpContext context,
        DauthChallengeService challenges,
        DauthTokenService tokens,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        var form = await Body.ReadFormAsync(context, cancellationToken);
        var challenge = Body.RequireString(form, "challenge");
        var clientId = Body.RequireString(form, "client_id");
        await RequireValidChallengeAsync(challenges, challenge, cancellationToken);

        var token = tokens.IssueDeviceToken(clientId, Body.OptionalBool(form, "ist"));
        return ConsoleResponses.Json(new DeviceTokenResponse(token.ExpiresIn, token.Token));
    }

    private static async Task<IResult> EdgeTokensAsync(
        HttpContext context,
        DauthChallengeService challenges,
        DauthTokenService tokens,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        var json = Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken));
        var challenge = Body.RequireString(json, "challenge");
        var requests = Body.RequireArray(json, "token_requests");
        await RequireValidChallengeAsync(challenges, challenge, cancellationToken);

        var results = new List<EdgeTokenResult>();
        foreach (var request in requests.EnumerateArray())
        {
            var item = Body.RequireObject(request);
            var clientId = Body.RequireString(item, "client_id");
            var vendorId = Body.RequireString(item, "vendor_id");
            var token = tokens.IssueEdgeToken();
            results.Add(new EdgeTokenResult(clientId, vendorId, token.Token, token.ExpiresIn));
        }

        return ConsoleResponses.Json(new EdgeTokenResults(results));
    }

    private static async Task<IResult> EdgeTokenAsync(
        HttpContext context,
        DauthChallengeService challenges,
        DauthTokenService tokens,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(tokens);

        var form = await Body.ReadFormAsync(context, cancellationToken);
        var challenge = Body.RequireString(form, "challenge");
        await RequireValidChallengeAsync(challenges, challenge, cancellationToken);

        var token = tokens.IssueEdgeToken();
        return ConsoleResponses.Json(new EdgeTokenResponse(token.ExpiresIn, token.Token));
    }

    // Неизвестный и истёкший вызов для вызывающего неразличимы, как у настоящего сервера.
    private static async Task RequireValidChallengeAsync(
        DauthChallengeService challenges,
        string challenge,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(challenges);
        if (await challenges.CheckAsync(challenge, cancellationToken) != DauthChallengeCheck.Valid)
        {
            throw new ConsoleRequestException(ChallengeExpiredCode, ChallengeExpiredMessage);
        }
    }
}
