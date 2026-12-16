using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты сервера аккаунтов консоли (BaaS) без пользователя: анонимный токен, наборы
/// ключей, снимок пользователей устройства, создание пользователя, вход по аккаунту
/// устройства и привязка. Маршруты выбираются по пути; наборы ключей ещё и по имени
/// сервера, потому что путь <c>/1.0.0/certificates</c> есть и у сервера аккаунтов
/// с другим идентификатором ключа. Токен приложения и идентификатор в запросе
/// анонимного токена не проверяются и не пишутся в журнал.
/// </summary>
internal static class BaasEndpoints
{
    /// <summary>Имена серверов BaaS: системный модуль аккаунта и модуль друзей.</summary>
    public static readonly string[] Hosts = ["m-lp1.baas.nintendo.com", "e0d67c509fb203858ebcb2fe3f88c2aa.baas.nintendo.com"];

    /// <summary>Путь пользователя по идентификатору: <c>/1.0.0/users/{id}</c>.</summary>
    public const string UserPath = "/1.0.0/users/{id}";

    /// <summary>Путь канала уведомлений: <c>/1.0.0/push_channels/{user}/{device}</c>.</summary>
    public const string PushChannelPath = "/1.0.0/push_channels/{user}/{device}";

    /// <summary>Путь аккаунта устройства пользователя: <c>/1.0.0/users/{id}/device_accounts/{device}</c>.</summary>
    public const string DeviceAccountPath = "/1.0.0/users/{id}/device_accounts/{device}";

    private const string UsersPath = "/1.0.0/users";

    // Код ошибки dauth в читателе не используется: отказы разбора заменяются ошибкой этой службы.
    private static readonly ConsoleRequests Body = new("0000");

    /// <summary>Добавляет маршруты BaaS без пользователя.</summary>
    public static void Map(RouteGroupBuilder group)
    {
        ArgumentNullException.ThrowIfNull(group);

        group.MapPost("/1.0.0/application/token", ApplicationTokenAsync);
        group.MapGet("/1.0.0/certificates", CertificatesAsync).RequireHost(Hosts);
        group.MapGet("/1.0.0/internal_certificates", CertificatesAsync).RequireHost(Hosts);
        group.MapPost("/1.0.0/devices/snapshot", SnapshotAsync);
        group.MapPost(UsersPath, CreateUserAsync);
        group.MapPost("/1.0.0/login", LoginAsync);
        group.MapPost("/1.0.0/federation", FederationAsync);
    }

    private static Task<IResult> ApplicationTokenAsync(HttpContext context, BaasTokenService tokens, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var form = await Body.ReadFormAsync(context, cancellationToken);
            _ = Body.RequireString(form, "grantType");
            _ = Body.RequireString(form, "assertion", ConsoleRequests.MaxTokenLength);
            _ = Body.OptionalString(form, "penneId", ConsoleRequests.MaxFieldLength);

            // Токен приложения не проверяется: анонимный токен нужен любой консоли.
            var token = tokens.IssueAnonymous();
            return ConsoleResponses.Json(new Dictionary<string, object>
            {
                ["accessToken"] = token.Token,
                ["tokenType"] = "Bearer",
                ["expiresIn"] = token.ExpiresIn,
            });
        });

    private static IResult CertificatesAsync(ConsoleIssuerKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return ConsoleResponses.Json(keys.BaasKeys);
    }

    private static Task<IResult> SnapshotAsync(HttpContext context, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
            ConsoleResponses.Json(BaasSnapshot.Persistent(
                BaasSnapshot.ReadUserIds(Body.RequireObject(await Body.ReadJsonAsync(context, cancellationToken))))));

    private static Task<IResult> CreateUserAsync(HttpContext context, BaasAccountService users, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var created = await users.CreateUserAsync(cancellationToken);
            context.Response.Headers.Location = "/1.0.0/users/" + created.User.Id;

            // Пароль аккаунта устройства показывается один раз, в этом ответе.
            return ConsoleResponses.Json(
                BaasUserDocument.From(created.User, created.User.AttributeString("nickname", string.Empty), created.DevicePassword),
                StatusCodes.Status201Created);
        });

    private static Task<IResult> LoginAsync(HttpContext context, BaasLoginService logins, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var form = await Body.ReadFormAsync(context, cancellationToken);
            var result = await logins.LoginAsync(
                Body.RequireString(form, "id"),
                Body.RequireString(form, "password"),
                Body.OptionalString(form, "appAuthNToken", ConsoleRequests.MaxTokenLength),
                cancellationToken);
            return Login(result, context);
        });

    private static Task<IResult> FederationAsync(HttpContext context, BaasLoginService logins, CancellationToken cancellationToken) =>
        BaasGuard.RunAsync(context, async () =>
        {
            var form = await Body.ReadFormAsync(context, cancellationToken);
            var result = await logins.FederateAsync(
                Body.RequireString(form, "id"),
                Body.RequireString(form, "password"),
                Body.RequireString(form, "idp"),
                Body.RequireString(form, "idToken", ConsoleRequests.MaxTokenLength),
                Body.OptionalString(form, "appAuthNToken", ConsoleRequests.MaxTokenLength),
                cancellationToken);
            return Login(result, context);
        });

    // Ответ входа и привязки: поля в порядке настоящего ответа, без presence и summary.
    internal static IResult Login(BaasLoginResult result, HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(result);
        ArgumentNullException.ThrowIfNull(context);

        var instance = ConsoleRoutePath.Template(context);
        return result.Status switch
        {
            BaasLoginStatus.Ok => ConsoleResponses.Json(new Dictionary<string, object>
            {
                ["expiresIn"] = result.AccessToken!.ExpiresIn,
                ["user"] = result.User!,
                ["idToken"] = result.IdToken!.Token,
                ["accessToken"] = result.AccessToken.Token,
                ["tokenType"] = "Bearer",
            }),
            BaasLoginStatus.UnknownDeviceAccount => throw ConsoleResponses.Reject(400, BaasErrorBody.UnknownDeviceAccount(instance)),
            BaasLoginStatus.InvalidApplicationToken => throw ConsoleResponses.Reject(400, BaasErrorBody.BadApplicationToken(instance)),
            BaasLoginStatus.InvalidIdentityProvider => throw ConsoleResponses.Reject(400, BaasErrorBody.BadIdentityProvider(instance)),
            BaasLoginStatus.InvalidIdToken => throw ConsoleResponses.Reject(400, BaasErrorBody.BadProviderAccount(instance)),
            _ => throw ConsoleResponses.Reject(403, BaasErrorBody.AccountUnavailable(instance)),
        };
    }
}
