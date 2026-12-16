using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;
using RunX.Admin;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Запрос моста от сценария страницы входа: вид отправки (<c>login</c> или <c>register</c>),
/// учётные данные и параметры запроса авторизации, которые консоль передала в адресе страницы.
/// </summary>
public sealed record ConsoleLoginBridgeRequest(
    string? Intent,
    string? Nickname,
    string? Password,
    string? PasswordRepeat,
    Dictionary<string, string>? Parameters);

/// <summary>Ответ моста: адрес возврата консоли с кодом авторизации либо сообщение об ошибке.</summary>
public sealed record ConsoleLoginBridgeReply(string? Callback, string? Error);

/// <summary>
/// Мост входа для браузера консоли. Страница входа открывается в браузере консоли по обычному HTTP:
/// по-другому её список адресов страницу не пускает. Чтобы пароль не шёл открытым текстом, страница
/// ничего не отправляет формой: её сценарий обращается к серверу RunX по HTTPS, а список браузера
/// запросы из JavaScript не ограничивает. Мост проверяет учётные данные и возвращает сценарию адрес
/// возврата консоли с кодом. Выключен без <see cref="ConsoleServicesOptions.BrowserBridgeOrigin"/>.
/// </summary>
internal static class ConsoleLoginBridgeEndpoints
{
    /// <summary>Путь страницы: вид адреса, который разрешён списком браузера консоли.</summary>
    public const string PagePath = "/translate";

    /// <summary>Путь моста на сервере RunX по HTTPS.</summary>
    public const string LoginPath = "/runx/console-login";

    private const string LoginIntent = "login";
    private const string RegisterIntent = "register";

    private const string IncompleteMessage = "Запрос неполный: вернитесь на консоль и начните привязку аккаунта заново.";
    private const string FailedMessage = "Вход не выполнен.";
    private const int ParameterCountMax = 16;

    private static readonly JsonSerializerOptions ReadingOptions = new(JsonSerializerDefaults.Web) { MaxDepth = 6 };

    /// <summary>Добавляет маршруты моста. Без адреса сервера RunX мост выключен и маршрутов нет.</summary>
    public static void Map(RouteGroupBuilder parsed, ConsoleServicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(parsed);
        ArgumentNullException.ThrowIfNull(options);
        if (options.BrowserBridgeOrigin is null)
        {
            return;
        }

        parsed.MapGet(PagePath, PageAsync);
        parsed.MapPost(LoginPath, LoginAsync)
            .RequireCors(ConsoleServicesOptions.BrowserBridgeCorsPolicy)
            .RequireRateLimiting(AdminRateLimit.PolicyName);
    }

    // Политика содержания страницы: только встроенные сценарий и стили (страница целиком собрана
    // сервером и не отражает запрос как разметку), соединения только с сервером RunX, отправка форм
    // запрещена, чтобы пароль случайно не ушёл формой по обычному HTTP.
    private static string ContentSecurityPolicy(ConsoleServicesOptions options) =>
        "default-src 'none'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; connect-src "
        + options.BrowserBridgeOrigin + "; form-action 'none'; base-uri 'none'; frame-ancestors 'none'";

    private static IResult PageAsync(HttpContext context, ConsoleServicesOptions options)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(options);

        var parameters = AccountsEndpoints.ReadParameters(context.Request.Query);
        if (parameters is null)
        {
            return Results.Text(AuthorizePage.RenderError(IncompleteMessage), AuthorizePage.ContentType, statusCode: StatusCodes.Status400BadRequest);
        }

        // Заголовок безопасности из общего конвейера заменяется политикой страницы.
        context.Response.Headers.ContentSecurityPolicy = ContentSecurityPolicy(options);
        context.Response.Headers.CacheControl = "no-store";
        return Results.Text(ConsoleLoginBridgePage.Render(options.BrowserBridgeOrigin + LoginPath, parameters), ConsoleLoginBridgePage.ContentType);
    }

    private static async Task<IResult> LoginAsync(
        HttpContext context,
        AccountAuthorizationService authorizations,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizations);

        ConsoleLoginBridgeRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ConsoleLoginBridgeRequest>(context.Request.Body, ReadingOptions, cancellationToken);
        }
        catch (JsonException)
        {
            body = null;
        }

        if (body?.Parameters is not { Count: > 0 and <= ParameterCountMax }
            || string.IsNullOrEmpty(body.Password)
            || (body.Intent != LoginIntent && body.Intent != RegisterIntent))
        {
            return ConsoleResponses.Json(new ConsoleLoginBridgeReply(null, IncompleteMessage), StatusCodes.Status400BadRequest);
        }

        AccountAuthorizationRequest request;
        try
        {
            request = AccountAuthorizationRequest.Parse(body.Parameters.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
        }
        catch (FormatException)
        {
            return ConsoleResponses.Json(new ConsoleLoginBridgeReply(null, IncompleteMessage), StatusCodes.Status400BadRequest);
        }

        var result = body.Intent == RegisterIntent
            ? await authorizations.RegisterAsync(request, body.Nickname, body.Password, body.PasswordRepeat, cancellationToken)
            : await authorizations.SignInAsync(request, body.Nickname, body.Password, cancellationToken);
        return result.Granted
            ? ConsoleResponses.Json(new ConsoleLoginBridgeReply(AccountCallback.Location(result.Code!, result.CodeValue!), null))
            : ConsoleResponses.Json(new ConsoleLoginBridgeReply(null, result.Error ?? FailedMessage));
    }
}
