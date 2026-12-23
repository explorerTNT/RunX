using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Primitives;
using RunX.Admin;
using RunX.ConsoleServices.Domain;

namespace RunX.ConsoleServices.Adapters;

/// <summary>
/// Маршруты сервера аккаунтов (Accounts) на имени <c>accounts.nintendo.com</c>: страница
/// входа RunX, единый вход по токену доступа и набор ключей издателя. Обмен кода и
/// токенов лежит в <see cref="AccountsTokenEndpoints"/>. Путь <c>/1.0.0/certificates</c>
/// привязан к имени сервера: у BaaS тот же путь с другим идентификатором ключа.
/// Пароли и токены из запроса в журнал не пишутся.
/// </summary>
internal static class AccountsEndpoints
{
    /// <summary>Имя сервера аккаунтов.</summary>
    public const string Host = "accounts.nintendo.com";

    /// <summary>Путь страницы входа и единого входа.</summary>
    public const string AuthorizePath = "/connect/1.0.0/authorize";

    /// <summary>Путь набора ключей издателя Accounts.</summary>
    public const string CertificatesPath = "/1.0.0/certificates";

    /// <summary>
    /// Путь страницы входа для браузера консоли. Браузер пускает только адреса из своего списка,
    /// среди них адрес поиска Google по обычному HTTP. Модуль заменяет адрес страницы на
    /// <c>http://…/search?…</c> с параметрами запроса авторизации, поэтому страница входа и отправка
    /// формы доступны и по этому пути.
    /// </summary>
    public const string SearchAliasPath = "/search";

    /// <summary>Адрес отправки формы на пути для браузера консоли: знак вопроса обязателен для списка браузера.</summary>
    public const string SearchAliasFormAction = "/search?runx";

    private const string InvalidRequestMessage =
        "Запрос авторизации неполный: вернитесь на консоль и начните привязку аккаунта заново.";

    private const string UnknownIntentMessage = "Неизвестное действие. Отправьте форму входа или форму регистрации.";

    // Код ошибки dauth в читателе не используется: отказы разбора заменяются ошибкой этой службы.
    private static readonly ConsoleRequests Body = new("0000");

    /// <summary>
    /// Добавляет маршруты Accounts. <paramref name="forms"/> принимает отправку формы:
    /// она защищена от подделки межсайтовых запросов и ограничена политикой скорости панели.
    /// Тот же путь принимает единый вход по токену доступа: к нему защита формы не относится.
    /// </summary>
    public static void Map(RouteGroupBuilder group, RouteGroupBuilder forms)
    {
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(forms);

        group.MapGet(AuthorizePath, AuthorizePageAsync);
        group.MapGet(SearchAliasPath, AuthorizePageAsync);
        AccountsTokenEndpoints.Map(group);
        group.MapGet(CertificatesPath, CertificatesAsync).RequireHost(Host);
        forms.MapPost(AuthorizePath, AuthorizeSubmitAsync)
            .AddEndpointFilter<ConsoleAntiforgeryFilter>()
            .RequireRateLimiting(AdminRateLimit.PolicyName);
        forms.MapPost(SearchAliasPath, AuthorizeSubmitAsync)
            .AddEndpointFilter<ConsoleAntiforgeryFilter>()
            .RequireRateLimiting(AdminRateLimit.PolicyName);
    }

    private static IResult CertificatesAsync(ConsoleIssuerKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        return ConsoleResponses.Json(keys.AccountsKeys);
    }

    private static IResult AuthorizePageAsync(HttpContext context, IAntiforgery antiforgery)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(antiforgery);

        // Заголовки запрета кеширования ставит служба защиты от подделки запроса вместе с cookie.
        var parameters = ReadParameters(context.Request.Query);
        if (parameters is null)
        {
            return PageError();
        }

        var tokens = antiforgery.GetAndStoreTokens(context);
        var model = AuthorizePageModel.ForRequest(tokens.FormFieldName, tokens.RequestToken!, parameters);
        return Page(AuthorizePage.Render(WithFormAction(context, model)));
    }

    // Формы отправляются на тот же путь, по которому открыта страница, когда это путь для браузера
    // консоли: адрес отправки тоже должен проходить список браузера.
    private static AuthorizePageModel WithFormAction(HttpContext context, AuthorizePageModel model) =>
        context.Request.Path.StartsWithSegments(SearchAliasPath) ? model.WithFormAction(SearchAliasFormAction) : model;

    private static async Task<IResult> AuthorizeSubmitAsync(
        HttpContext context,
        AccountAuthorizationService authorizations,
        AccountTokenReader tokens,
        IAntiforgery antiforgery,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(authorizations);
        ArgumentNullException.ThrowIfNull(tokens);
        ArgumentNullException.ThrowIfNull(loggerFactory);

        // Запрос с токеном доступа в заголовке это не отправка формы, а единый вход:
        // системный апплет консоли получает код авторизации без страницы входа.
        if (ConsoleBearer.Read(context.Request) is { } accessToken)
        {
            return await AccountSingleSignOn.RespondAsync(context, accessToken, authorizations, tokens, loggerFactory, cancellationToken);
        }

        ArgumentNullException.ThrowIfNull(antiforgery);
        IFormCollection form;
        try
        {
            form = await Body.ReadFormAsync(context, cancellationToken);
        }
        catch (ConsoleRequestException)
        {
            return PageError();
        }

        var parameters = ReadParameters(form);
        if (parameters is null)
        {
            return PageError();
        }

        var antiforgeryTokens = antiforgery.GetAndStoreTokens(context);
        var model = WithFormAction(
            context, AuthorizePageModel.ForRequest(antiforgeryTokens.FormFieldName, antiforgeryTokens.RequestToken!, parameters));

        var intent = Optional(form, AuthorizePage.IntentField) ?? string.Empty;
        var nickname = Optional(form, "nickname");
        if (intent is not (AuthorizePageModel.SignInIntent or AuthorizePageModel.RegisterIntent))
        {
            return Page(AuthorizePage.Render(model.WithError(string.Empty, UnknownIntentMessage, nickname)));
        }

        // Неверный пароль возвращает ту же страницу с сообщением и код 200.
        var request = AccountAuthorizationRequest.Parse(parameters.Select(pair => new KeyValuePair<string, string?>(pair.Key, pair.Value)));
        var password = Optional(form, "password");
        var result = intent == AuthorizePageModel.SignInIntent
            ? await authorizations.SignInAsync(request, nickname, password, cancellationToken)
            : await authorizations.RegisterAsync(request, nickname, password, Optional(form, "passwordRepeat"), cancellationToken);
        return result.Granted
            ? Redirect(context, result.Code!, result.CodeValue!)
            : Page(AuthorizePage.Render(model.WithError(intent, result.Error, nickname)));
    }

    private static IResult Redirect(HttpContext context, AuthorizationCode code, string codeValue)
    {
        ArgumentNullException.ThrowIfNull(context);
        // Заголовок задаётся строкой без разбора адреса: адрес возврата собирает AccountCallback.
        context.Response.Headers[Microsoft.Net.Http.Headers.HeaderNames.Location] = AccountCallback.Location(code, codeValue);
        return Results.StatusCode(StatusCodes.Status302Found);
    }

    private static IResult Page(string html) => Results.Text(html, AuthorizePage.ContentType);

    private static IResult PageError() => Results.Text(
        AuthorizePage.RenderError(InvalidRequestMessage), AuthorizePage.ContentType, statusCode: StatusCodes.Status400BadRequest);

    private static string? Optional(IFormCollection form, string name)
    {
        try
        {
            return Body.OptionalString(form, name, ConsoleRequests.MaxTokenLength);
        }
        catch (ConsoleRequestException)
        {
            return null;
        }
    }

    // Параметры запроса авторизации: из строки запроса или из скрытых полей формы.
    // Поля самой формы (вид отправки, ник, пароль, маркер защиты) параметрами не являются.
    internal static IReadOnlyDictionary<string, string>? ReadParameters(IEnumerable<KeyValuePair<string, StringValues>> source)
    {
        try
        {
            return AccountAuthorizationRequest.Parse(
                source.Where(pair => !AccountAuthorizationRequest.IsFormField(pair.Key))
                    .Select(pair => new KeyValuePair<string, string?>(pair.Key, Join(pair.Value)))).Parameters;
        }
        catch (FormatException)
        {
            return null;
        }
    }

    internal static string Join(StringValues values) => StringValues.IsNullOrEmpty(values) ? string.Empty : values.ToString()!;
}
